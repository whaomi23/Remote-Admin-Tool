import base64
import os
import threading
import time
import json
from datetime import datetime, timedelta
from typing import Dict, Any

from flask import Flask, request, jsonify, abort, send_from_directory
from flask_socketio import SocketIO, join_room, emit


socketio = SocketIO(cors_allowed_origins="*")


def create_app() -> Flask:
    app = Flask(__name__, static_folder="static", template_folder="templates")

    # bind socketio to app
    socketio.init_app(app)

    api_token = os.environ.get("API_TOKEN", "supersecreto123")

    clients: Dict[str, Dict[str, Any]] = {}
    frames: Dict[str, Dict[str, Any]] = {}
    commands_queues: Dict[str, list] = {}
    client_logs: Dict[str, list] = {}  # Almacenar logs de clientes
    client_fs_cache: Dict[str, Dict[str, Any]] = {}  # Cache simple de exploración de FS (simulada)

    lock = threading.Lock()

    def require_bearer_token():
        auth = request.headers.get("Authorization", "")
        if not auth.startswith("Bearer "):
            abort(401)
        token = auth.split(" ", 1)[1]
        if token != api_token:
            abort(403)

    @app.route("/api/register", methods=["POST"])
    def register():
        require_bearer_token()
        data = request.get_json(silent=True) or {}
        guid = str(data.get("guid") or "").strip()
        if not guid:
            return jsonify({"error": "guid requerido"}), 400
        hostname = str(data.get("hostname") or "?")
        ip = str(data.get("ip") or "?")
        with lock:
            clients[guid] = {
                "guid": guid,
                "hostname": hostname,
                "ip": ip,
                "last_seen": datetime.utcnow().isoformat() + "Z",
            }
        return jsonify({"ok": True})

    @app.route("/api/heartbeat", methods=["POST"])
    def heartbeat():
        require_bearer_token()
        data = request.get_json(silent=True) or {}
        guid = str(data.get("guid") or "").strip()
        if not guid:
            return jsonify({"error": "guid requerido"}), 400
        with lock:
            info = clients.get(guid)
            if not info:
                clients[guid] = {"guid": guid, "hostname": "?", "ip": "?", "last_seen": datetime.utcnow().isoformat() + "Z"}
            else:
                info["last_seen"] = datetime.utcnow().isoformat() + "Z"
        return jsonify({"ok": True})

    @app.route("/api/frame", methods=["POST"])
    def frame():
        require_bearer_token()
        data = request.get_json(silent=True) or {}
        guid = str(data.get("guid") or "").strip()
        frame_b64 = data.get("frame")
        width = int(data.get("width") or 0)
        height = int(data.get("height") or 0)
        if not guid or not frame_b64:
            return jsonify({"error": "guid y frame requeridos"}), 400
        try:
            # validate base64
            base64.b64decode(frame_b64, validate=True)
        except Exception:
            return jsonify({"error": "frame no es base64 valido"}), 400
        with lock:
            frames[guid] = {
                "guid": guid,
                "frame": frame_b64,
                "width": width,
                "height": height,
                "ts": datetime.utcnow().isoformat() + "Z",
            }
            info = clients.get(guid)
            if info:
                info["last_seen"] = datetime.utcnow().isoformat() + "Z"
        return jsonify({"ok": True})

    @app.route("/api/commands/<guid>/pull", methods=["POST"])
    def pull_command(guid: str):
        require_bearer_token()
        guid = str(guid or "").strip()
        if not guid:
            return jsonify({"error": "guid requerido"}), 400
        with lock:
            q = commands_queues.get(guid) or []
            if not q:
                return ("", 204)
            cmd = q.pop(0)
            commands_queues[guid] = q
        return jsonify({"ok": True, "command": cmd})

    @app.route("/api/commands/<guid>/info-disco", methods=["POST"])
    def send_disk_info_command(guid: str):
        """Envía comando info-disco a un cliente específico"""
        require_bearer_token()
        guid = str(guid or "").strip()
        if not guid:
            return jsonify({"error": "guid requerido"}), 400
        
        # Verificar que el cliente existe
        with lock:
            if guid not in clients:
                return jsonify({"error": "Cliente no encontrado"}), 404
        
        # Crear comando info-disco
        command = {
            "type": "system",
            "action": "info-disco",
            "timestamp": datetime.utcnow().isoformat() + "Z"
        }
        
        # Agregar comando a la cola del cliente
        with lock:
            if guid not in commands_queues:
                commands_queues[guid] = []
            commands_queues[guid].append(command)
        
        return jsonify({
            "ok": True, 
            "message": "Comando info-disco enviado",
            "command": command,
            "client": clients.get(guid, {}).get("hostname", "Unknown")
        })

    @app.route("/clients")
    def list_clients():
        with lock:
            now = datetime.utcnow()
            items = []
            for guid, info in clients.items():
                last_seen = info.get("last_seen")
                age = None
                if last_seen:
                    try:
                        dt = datetime.fromisoformat(last_seen.replace("Z", ""))
                        age = (now - dt).total_seconds()
                    except Exception:
                        age = None
                # Solo incluir clientes activos (vistos en los últimos 60 segundos)
                if age is not None and age < 60:
                    items.append({
                        "guid": guid,
                        "hostname": info.get("hostname", "Sin nombre"),
                        "ip": info.get("ip", "Desconocida"),
                        "last_seen": last_seen,
                        "age_seconds": age,
                        "status": "active" if age < 10 else "inactive"
                    })
            return jsonify(items)

    @app.route("/api/clients/<guid>/fs", methods=["GET"])
    def browse_client_fs(guid: str):
        """Explorar FS delegando al cliente vía comando list_disco y leyendo logs.
        - path: ruta solicitada, p.ej. C:\
        """
        require_bearer_token()
        guid = str(guid or "").strip()
        if not guid:
            return jsonify({"error": "guid requerido"}), 400
        with lock:
            if guid not in clients:
                return jsonify({"error": "Cliente no encontrado"}), 404

        requested_path = request.args.get("path", "").strip()

        # Encolar comando para el cliente
        command = {"type": "system", "action": "list_disco", "path": requested_path, "timestamp": datetime.utcnow().isoformat() + "Z"}
        with lock:
            q = commands_queues.get(guid)
            if q is None:
                q = []
                commands_queues[guid] = q
            q.append(command)

        # Esperar hasta 4s a que el cliente envíe logs [fs] payload
        deadline = time.time() + 4.0
        while time.time() < deadline:
            time.sleep(0.2)
            with lock:
                logs = client_logs.get(guid, [])
                # Buscar el último payload de fs
                for log in reversed(logs):
                    msg = log.get("message", "")
                    if msg.startswith("[fs] payload: "):
                        try:
                            json_str = msg[len("[fs] payload: "):]
                            entries = []
                            try:
                                entries = (json.loads(json_str))
                            except Exception:
                                # Si falla JSON, devolver texto bruto
                                return jsonify({"cwd": requested_path, "entries_text": json_str, "error": None})
                            # Normalizar campos para la UI
                            norm = []
                            for e in entries:
                                etype = e.get("Type") or e.get("type") or "file"
                                norm.append({
                                    "name": e.get("Name") or e.get("name"),
                                    "path": e.get("Path") or e.get("path"),
                                    "type": "dir" if etype == "directory" else ("file" if etype == "file" else etype),
                                    "size": e.get("Size") or 0,
                                    "modified": e.get("LastModified") or e.get("modified")
                                })
                            return jsonify({"cwd": requested_path, "entries": norm})
                        except Exception:
                            # Ignorar errores no controlados de parseo/normalización y seguir esperando
                            pass
                    if msg.startswith("[fs] ❌"):
                        return jsonify({"cwd": requested_path, "error": msg}), 500

        # Timeout
        return jsonify({"cwd": requested_path, "error": "Timeout esperando respuesta del cliente"}), 504

    @app.route("/api/clients/guids")
    def get_client_guids():
        """Endpoint para obtener todos los GUIDs de clientes conectados"""
        with lock:
            now = datetime.utcnow()
            guids = []
            for guid, info in clients.items():
                last_seen = info.get("last_seen")
                age = None
                if last_seen:
                    try:
                        dt = datetime.fromisoformat(last_seen.replace("Z", ""))
                        age = (now - dt).total_seconds()
                    except Exception:
                        age = None
                
                # Solo incluir clientes activos (vistos en los últimos 30 segundos)
                if age is not None and age < 30:
                    guids.append({
                        "guid": guid,
                        "hostname": info.get("hostname", "Sin nombre"),
                        "ip": info.get("ip", "Desconocida"),
                        "age_seconds": age,
                        "status": "active" if age < 10 else "inactive"
                    })
        return jsonify(guids)

    @app.route("/clients/<guid>")
    def view_client(guid: str):
        return send_from_directory(app.static_folder, "viewer.html")

    @app.route("/api/clients/<guid>/latest")
    def latest_frame(guid: str):
        with lock:
            item = frames.get(guid)
            if not item:
                return jsonify({"error": "sin frame"}), 404
        return jsonify(item)

    @app.route("/api/clients/<guid>/logs")
    def get_client_logs(guid: str):
        """Endpoint para obtener logs recientes de un cliente específico"""
        require_bearer_token()
        
        with lock:
            if guid not in clients:
                return jsonify({"error": "Cliente no encontrado"}), 404
            
            # Obtener logs reales del cliente
            logs = client_logs.get(guid, [])
            print(f"[DEBUG] Devolviendo {len(logs)} logs reales para {guid}")
            return jsonify(logs)

    @app.route("/api/clients/<guid>/send-logs", methods=["POST"])
    def receive_client_logs(guid: str):
        """Endpoint para recibir logs del cliente"""
        require_bearer_token()
        
        data = request.get_json(silent=True) or {}
        logs = data.get("logs", [])
        
        print(f"[DEBUG] Recibiendo {len(logs)} logs del cliente {guid}")
        
        if not isinstance(logs, list):
            return jsonify({"error": "logs debe ser una lista"}), 400
        
        with lock:
            if guid not in client_logs:
                client_logs[guid] = []
            
            # Agregar timestamp a cada log
            for log in logs:
                if isinstance(log, str):
                    log_entry = {
                        "timestamp": datetime.utcnow().isoformat() + "Z",
                        "level": "system",
                        "message": log
                    }
                else:
                    log_entry = {
                        "timestamp": datetime.utcnow().isoformat() + "Z",
                        "level": log.get("level", "system"),
                        "message": log.get("message", str(log))
                    }
                
                client_logs[guid].append(log_entry)
                print(f"[DEBUG] Log agregado: {log_entry['message']}")
            
            # Mantener solo los últimos 100 logs por cliente
            if len(client_logs[guid]) > 100:
                client_logs[guid] = client_logs[guid][-100:]
        
        print(f"[DEBUG] Total logs para {guid}: {len(client_logs[guid])}")
        return jsonify({"ok": True, "received": len(logs)})

    @app.route("/")
    def root():
        return send_from_directory(app.static_folder, "dashboard.html")

    # --- Socket.IO control channel ---
    @socketio.on("join")
    def on_join(data):
        guid = str((data or {}).get("guid") or "").strip()
        if not guid:
            return
        join_room(guid)
        print(f"[socketio] join room guid={guid}")
        emit("joined", {"room": guid})

    @socketio.on("mouse")
    def on_mouse(data):
        # Expect: { guid, kind: 'move'|'click', x: 0..1, y: 0..1, button?: 'left'|'right' }
        guid = str((data or {}).get("guid") or "").strip()
        if not guid:
            return
        try:
            kind = (data or {}).get("kind")
            x = (data or {}).get("x")
            y = (data or {}).get("y")
            print(f"[socketio] mouse guid={guid} kind={kind} x={x} y={y}")
        except Exception:
            pass
        emit("mouse", data, room=guid)

    @socketio.on("command")
    def on_command(data):
        # Expect: generic command; for mouse: { type:'mouse', action:'move'|'click', guid, x, y, button? }
        guid = str((data or {}).get("guid") or "").strip()
        if not guid:
            return
        try:
            ctype = (data or {}).get("type")
            action = (data or {}).get("action")
            x = (data or {}).get("x")
            y = (data or {}).get("y")
            print(f"[socketio] command type={ctype} action={action} guid={guid} x={x} y={y}")
        except Exception:
            pass
        # Emitir por Socket.IO
        emit("command", data, room=guid)
        # Encolar para clientes que usan REST polling
        try:
            with lock:
                q = commands_queues.get(guid)
                if q is None:
                    q = []
                    commands_queues[guid] = q
                q.append(data)
        except Exception:
            pass

    return app


app = create_app()

if __name__ == "__main__":
    host = os.environ.get("FLASK_HOST", "0.0.0.0")
    port = int(os.environ.get("FLASK_PORT", "8000"))
    debug = os.environ.get("FLASK_DEBUG", "0") == "1"
    # Use global SocketIO runner to serve websockets
    socketio.run(app, host=host, port=port, debug=debug)




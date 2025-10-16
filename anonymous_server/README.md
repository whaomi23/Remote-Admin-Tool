Anonymous Server (Flask)
========================

Servidor compatible con el cliente `Anonymous-Cliente`.

Instalación
-----------

```bash
python -m venv .venv
. .venv/Scripts/activate  # PowerShell en Windows
pip install -r anonymous_server/requirements.txt
```

Ejecutar
--------

```bash
$env:API_TOKEN="supersecreto123"; $env:FLASK_PORT="8000"; python anonymous_server/app.py
```

Endpoints
---------

- POST `/api/register`  (Bearer API_TOKEN)
- POST `/api/heartbeat` (Bearer API_TOKEN)
- POST `/api/frame`     (Bearer API_TOKEN)
- GET  `/clients`
- GET  `/clients/<guid>`
- GET  `/api/clients/<guid>/latest`
 
Control remoto (Socket.IO)
--------------------------

- El visor (`/clients/<guid>`) incluye un toggle "Control remoto". Al activarlo:
  - Se conecta por Socket.IO al servidor y se une al room del GUID.
  - Envía eventos de ratón: `move` (x,y normalizados 0..1) y `click` (botón izq/der).
- El cliente .NET escucha `mouse` y usa `user32.dll` para mover/clickear.

Requisitos adicionales para control remoto:

```bash
pip install flask-socketio python-socketio python-engineio
```

Cliente .NET
------------

En `Anonymous-Cliente/Anonymous-Cliente/App.config` asegúrate que:

- `ServerBase` = `http://127.0.0.1:8000`
- `ApiToken`   = el mismo `API_TOKEN`
- `UseSocketIO` puede quedar en `false` (el servidor actual usa REST).



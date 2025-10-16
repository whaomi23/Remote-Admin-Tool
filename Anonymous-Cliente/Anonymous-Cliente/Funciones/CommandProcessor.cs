using Anonymous_Cliente.Modelos;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SocketIOClient;
using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Anonymous_Cliente.Funciones
{
    public class CommandProcessor
    {
        private readonly Action<string> _appendLog;
        private readonly Action<string, Color> _updateRcLabel;
        private readonly MouseController _mouse;
        private readonly SystemCommandExecutor _systemExec;
        private volatile bool _remoteControlEnabled = false;

        public CommandProcessor(Action<string> appendLog, Action<string, Color> updateRcLabel, MouseController mouse, SystemCommandExecutor systemExec)
        {
            _appendLog = appendLog;
            _updateRcLabel = updateRcLabel;
            _mouse = mouse;
            _systemExec = systemExec;
        }

        public bool RemoteControlEnabled => _remoteControlEnabled;

        public void ProcessCommand(SocketIOResponse resp)
        {
            try
            {
                JToken tok = null;
                try { tok = resp.GetValue<JToken>(0); } catch { }
                var rawPayload = tok?.ToString();
                if (string.IsNullOrWhiteSpace(rawPayload)) return;

                _appendLog($"[cmdproc] raw payload: {rawPayload}");
                Debug.WriteLine($"[cmdproc] raw payload: {rawPayload}");

                var baseCmd = JsonConvert.DeserializeObject<BaseCommand>(rawPayload);
                if (baseCmd == null || string.IsNullOrWhiteSpace(baseCmd.Type)) return;

                switch (baseCmd.Type.ToLower())
                {
                    case "control":
                        var controlCmd = JsonConvert.DeserializeObject<ControlCommand>(rawPayload);
                        HandleControlCommand(controlCmd);
                        break;
                    case "mouse":
                        var mouseCmd = JsonConvert.DeserializeObject<MouseCommand>(rawPayload);
                        HandleMouseCommand(mouseCmd);
                        break;
                    case "system":
                        // ignorado aquí (se maneja en TryProcess con payload crudo)
                        break;
                    default:
                        _appendLog($"[cmdproc] Unknown command type: {baseCmd.Type}");
                        Debug.WriteLine($"[cmdproc] Unknown command type: {baseCmd.Type}");
                        break;
                }
            }
            catch (Exception ex)
            {
                _appendLog($"[cmdproc] Error processing command: {ex.Message}");
                Debug.WriteLine($"[cmdproc] Error processing command: {ex.Message}");
            }
        }

        public bool TryProcess(string rawPayload)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(rawPayload)) return false;
                var baseCmd = JsonConvert.DeserializeObject<BaseCommand>(rawPayload);
                if (baseCmd == null || string.IsNullOrWhiteSpace(baseCmd.Type)) return false;
                switch (baseCmd.Type.ToLower())
                {
                    case "control":
                        HandleControlCommand(JsonConvert.DeserializeObject<ControlCommand>(rawPayload));
                        return true;
                    case "mouse":
                        HandleMouseCommand(JsonConvert.DeserializeObject<MouseCommand>(rawPayload));
                        return true;
                    case "system":
                        var jo = JObject.Parse(rawPayload);
                        var act = jo.Value<string>("action") ?? string.Empty;
                        _appendLog($"[system] recibido: {rawPayload}");
                        if (string.Equals(act, "list_disco", StringComparison.OrdinalIgnoreCase))
                        {
                            var path = jo.Value<string>("path") ?? string.Empty;
                            _systemExec?.ExecuteListDirectory(path);
                            return true;
                        }
                        _systemExec?.Execute(act);
                        return true;
                }
            }
            catch (Exception ex)
            {
                _appendLog($"[cmdproc] error: {ex.Message}");
            }
            return false;
        }

        private void HandleControlCommand(ControlCommand cmd)
        {
            if (cmd == null) return;
            bool enable = string.Equals(cmd.Action, "enable", StringComparison.OrdinalIgnoreCase);
            _remoteControlEnabled = enable;
            _appendLog($"[rc] {(enable ? "enabled" : "disabled")}");
            Debug.WriteLine($"[rc] {(enable ? "enabled" : "disabled")}");
            _updateRcLabel(enable ? "RC: habilitado" : "RC: deshabilitado", enable ? Color.LimeGreen : Color.Gray);
        }

        private void HandleMouseCommand(MouseCommand cmd)
        {
            if (cmd == null) return;
            if (!_remoteControlEnabled)
            {
                var x0 = cmd.X ?? 0;
                var y0 = cmd.Y ?? 0;
                _appendLog($"[mouse] ignored (RC disabled): {cmd.Action} x={x0:F3} y={y0:F3}");
                Debug.WriteLine($"[mouse] ignored (RC disabled): {cmd.Action} x={x0:F3} y={y0:F3}");
                return;
            }

            var x = cmd.X ?? 0;
            var y = cmd.Y ?? 0;
            _appendLog($"[mouse] kind={cmd.Action} x={x:F3} y={y:F3} btn={cmd.Button}");
            Debug.WriteLine($"[mouse] kind={cmd.Action} x={x:F3} y={y:F3} btn={cmd.Button}");

            if (string.Equals(cmd.Action, "click", StringComparison.OrdinalIgnoreCase))
            {
                _mouse.Click(cmd.Button, x, y);
            }
            else
            {
                _mouse.MoveNormalized(x, y);
            }
        }
    }
}



using System;
using Newtonsoft.Json.Linq;
using SocketIOClient;

namespace Anonymous_Cliente.Funciones
{
    public class SocketEventBinder
    {
        private readonly SocketIOClient.SocketIO _socket;
        private readonly Action ensureJoined;
        private readonly Action<string> appendLog;
        private readonly Func<string, bool> tryProcess;

        public SocketEventBinder(SocketIOClient.SocketIO socket,
                                 Action ensureJoined,
                                 Action<string> appendLog,
                                 Func<string, bool> tryProcess)
        {
            _socket = socket;
            this.ensureJoined = ensureJoined;
            this.appendLog = appendLog;
            this.tryProcess = tryProcess;
        }

        public void Bind()
        {
            if (_socket == null) return;
            _socket.OnConnected += (sender, e) => { try { Console.WriteLine("[socket] connected"); } catch { } ensureJoined(); };
            _socket.OnDisconnected += (sender, reason) => { try { Console.WriteLine($"[socket] disconnected: {reason}"); } catch { } };
            _socket.OnError += (sender, err) => { try { Console.WriteLine($"[socket] error: {err}"); } catch { } };
            _socket.OnReconnectAttempt += (sender, attempt) => { try { Console.WriteLine($"[socket] reconnect attempt {attempt}"); } catch { } };
            _socket.On("joined", (resp) => { try { Console.WriteLine($"[socket] joined ack: {resp}"); } catch { } });

            _socket.On("mouse", async (resp) =>
            {
                try
                {
                    try { Console.WriteLine($"[socket] mouse raw: {resp}"); appendLog?.Invoke($"[socket] mouse raw: {resp}"); } catch { }
                    var raw = resp.GetValue<JToken>(0)?.ToString();
                    if (!string.IsNullOrWhiteSpace(raw)) tryProcess?.Invoke(raw);
                }
                catch { }
            });

            _socket.On("command", async (resp) =>
            {
                try
                {
                    try { Console.WriteLine($"[socket] command raw: {resp}"); appendLog?.Invoke($"[socket] command raw: {resp}"); } catch { }
                    var raw = resp.GetValue<JToken>(0)?.ToString();
                    if (!string.IsNullOrWhiteSpace(raw)) tryProcess?.Invoke(raw);
                }
                catch { }
            });
        }
    }
}

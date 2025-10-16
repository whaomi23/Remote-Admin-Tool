using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing.Imaging;
using System.Configuration;
using System.Net.Http;
using System.Net.Http.Headers;
using System.IO;
using System.Runtime.InteropServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SocketIOClient;
using System.Diagnostics;
using Anonymous_Cliente.Funciones;
using Anonymous_Cliente.Modelos;
namespace Anonymous_Cliente
{
    public partial class Form1 : Form
    {
        private Guid clientGuid;
        private string guidFile;
        private string serverBase;
        private string apiToken;
        private int intervalMs;
        private int jpegQuality;
        private int targetWidth;
        private HttpClient http = new HttpClient();
        private SocketIOClient.SocketIO socket;
        private bool useSocketIO;
        private string gatewayUrl;
        private Timer timerJoin;
        private Timer timerCommandPull;
        private Label rcLabel;
        private Timer timerRc;
        private static bool consoleReady = false;
        private RichTextBox logBox;
        private CommandProcessor commandProcessor;
        private MouseController mouseController;
        private SystemCommandExecutor systemCommandExecutor;
        private FrameStreamer frameStreamer;

        public Form1()
        {
            InitializeComponent();
            this.Shown += Form1_Shown;
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            serverBase = ConfigurationManager.AppSettings["ServerBase"] ?? "http://192.168.1.108:8000";
            apiToken = ConfigurationManager.AppSettings["ApiToken"] ?? "supersecreto123";
            intervalMs = int.TryParse(ConfigurationManager.AppSettings["IntervalMs"], out var im) ? im : 250;
            jpegQuality = int.TryParse(ConfigurationManager.AppSettings["JpegQuality"], out var jq) ? jq : 50;
            targetWidth = int.TryParse(ConfigurationManager.AppSettings["TargetWidth"], out var tw) ? tw : 1280;

            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiToken);
            useSocketIO = (ConfigurationManager.AppSettings["UseSocketIO"] ?? "false").Equals("true", StringComparison.OrdinalIgnoreCase);
            gatewayUrl = ConfigurationManager.AppSettings["GatewayUrl"];
            try
            {
                // Si no se configura GatewayUrl, o quedó un default antiguo (127.0.0.1:3000), usar host:puerto de ServerBase
                if (string.IsNullOrWhiteSpace(gatewayUrl) || gatewayUrl.Contains("127.0.0.1:3000"))
                {
                    if (Uri.TryCreate(serverBase, UriKind.Absolute, out var sb))
                    {
                        var port = sb.IsDefaultPort ? 80 : sb.Port;
                        gatewayUrl = $"{sb.Scheme}://{sb.Host}:{port}";
                    }
                    else
                    {
                        gatewayUrl = serverBase; // fallback
                    }
                }
            }
            catch { gatewayUrl = serverBase; }

            // Asegurar GUID antes de configurar Socket.IO y timers de join
            guidFile = Path.Combine(Application.StartupPath, "client_guid.txt");
            if (File.Exists(guidFile) && Guid.TryParse(File.ReadAllText(guidFile).Trim(), out var parsed))
            {
                clientGuid = parsed;
            }
            else
            {
                clientGuid = Guid.NewGuid();
                File.WriteAllText(guidFile, clientGuid.ToString());
            }

            if (useSocketIO)
            {
                try { Console.WriteLine($"[socket] connecting to {gatewayUrl}"); } catch { }
                Console.WriteLine($"[socket] connecting to {gatewayUrl}");
                socket = new SocketIOClient.SocketIO(gatewayUrl, new SocketIOClient.SocketIOOptions { Reconnection = true });
                SetupSocketHandlers();
                _ = socket.ConnectAsync();

                // Timer para asegurar join periódico al room del GUID
                timerJoin = new Timer();
                timerJoin.Interval = 2000;
                timerJoin.Tick += (s2, e2) => { EnsureSocketJoined(); };
                timerJoin.Start();
            }

            // Inicializar streamer de frames (REST o Socket.IO según config)
            frameStreamer = new FrameStreamer(
                httpClient: http,
                serverBase: serverBase,
                apiToken: apiToken,
                useSocketIO: useSocketIO,
                socket: socket,
                jpegQuality: jpegQuality,
                targetWidth: targetWidth
            );

            // Timer REST polling de comandos (como fallback o modo sin Socket.IO)
            timerCommandPull = new Timer();
            timerCommandPull.Interval = 1000; // cada 1s
            timerCommandPull.Tick += async (s3, e3) =>
            {
                try
                {
                    var url = $"{serverBase}/api/commands/{clientGuid}/pull";
                    var req = new HttpRequestMessage(HttpMethod.Post, url);
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiToken);
                    using (var resp = await http.SendAsync(req))
                    {
                        if (resp.StatusCode == System.Net.HttpStatusCode.NoContent) return; // sin comandos
                        resp.EnsureSuccessStatusCode();
                        var text = await resp.Content.ReadAsStringAsync();
                        if (!string.IsNullOrWhiteSpace(text))
                        {
                            try
                            {
                                var jo = JObject.Parse(text);
                                var cmdTok = jo["command"];
                                if (cmdTok != null)
                                {
                                    var raw = cmdTok.ToString();
                                    AppendLog($"[rest-cmd] {raw}");
                                    commandProcessor.TryProcess(raw);
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch (Exception ex)
                {
                    // no inundar logs si falla
                }
            };
            timerCommandPull.Start();

            timerFrame.Interval = intervalMs;
            lblStatus.Text = $"Estado: Listo (GUID {clientGuid})";

            // Label visual para confirmar recepción de control remoto
            rcLabel = new Label();
            rcLabel.AutoSize = true;
            rcLabel.Name = "lblRC";
            rcLabel.Text = "RC: (sin datos)";
            rcLabel.ForeColor = Color.DeepSkyBlue;
            // colocar debajo del status
            rcLabel.Location = new Point(12, lblStatus.Bottom + 8);
            this.Controls.Add(rcLabel);

            // Timer para limpiar el texto tras breve tiempo
            timerRc = new Timer();
            timerRc.Interval = 1200;
            timerRc.Tick += (s, ev) => { rcLabel.Text = "RC: (sin datos)"; timerRc.Stop(); };

            // Preparar consola si vamos a usar Socket.IO
            if (useSocketIO) EnsureConsole();

            // RichTextBox para logs visibles en UI
            logBox = new RichTextBox();
            logBox.Name = "rtbLogs";
            logBox.ReadOnly = true;
            logBox.BackColor = Color.Black;
            logBox.ForeColor = Color.Lime;
            logBox.Font = new Font(FontFamily.GenericMonospace, 9f, FontStyle.Regular);
            // posición debajo del rcLabel
            logBox.Location = new Point(12, rcLabel.Bottom + 8);
            logBox.Size = new Size(this.ClientSize.Width - 24, Math.Max(120, this.ClientSize.Height / 4));
            logBox.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            this.Controls.Add(logBox);

            // Inicializar controlador de mouse y procesador de comandos
            mouseController = new MouseController();
            systemCommandExecutor = new SystemCommandExecutor(
                log: (s) => AppendLog(s),
                httpClient: http,
                serverBase: serverBase,
                apiToken: apiToken,
                clientGuid: clientGuid
            );
            commandProcessor = new CommandProcessor(
                appendLog: (s) => AppendLog(s),
                updateRcLabel: (text, color) =>
                {
                    try
                    {
                        this.BeginInvoke((Action)(() =>
                        {
                            rcLabel.Text = text;
                            rcLabel.ForeColor = color;
                        }));
                    }
                    catch { }
                },
                mouse: mouseController,
                systemExec: systemCommandExecutor
            );
        }

        private async void btnStart_Click(object sender, EventArgs e)
        {
            btnStart.Enabled = false;
            try
            {
                var payload = new { guid = clientGuid.ToString(), hostname = Environment.MachineName, ip = GetLocalIPv4() ?? "0.0.0.0" };
                // SIEMPRE registrar por REST para garantizar alta en BD
                var ok = await TryPostJson($"{serverBase}/api/register", payload);
                lblStatus.Text = ok ? "Registrado en servidor" : "Error registro (ver logs)";
                // Además, si hay Socket.IO, emite también
                if (useSocketIO && socket != null && socket.Connected)
                {
                    await socket.EmitAsync("register", payload);
                }
                timerHeartbeat.Start();
                timerFrame.Start();
                lblStatus.Text = "Estado: Transmitiendo";
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Error al iniciar: " + ex.Message;
                btnStart.Enabled = true;
            }
        }

        private void btnStop_Click(object sender, EventArgs e)
        {
            timerFrame.Stop();
            timerHeartbeat.Stop();
            lblStatus.Text = "Estado: Detenido";
            btnStart.Enabled = true;
        }

        private async void timerHeartbeat_Tick(object sender, EventArgs e)
        {
            try
            {
                var payload = new { guid = clientGuid.ToString() };
                // SIEMPRE heartbeat por REST
                var ok = await TryPostJson($"{serverBase}/api/heartbeat", payload);
                if (ok) lblStatus.Text = "Heartbeat OK";
                if (useSocketIO && socket != null && socket.Connected)
                {
                    await socket.EmitAsync("heartbeat", payload);
                }
            }
            catch { }
        }

        private async void timerFrame_Tick(object sender, EventArgs e)
        {
            try
            {
                await frameStreamer.SendFrameAsync(clientGuid);
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Error frame: " + ex.Message;
            }
        }

        private async Task<bool> TryPostJson(string url, object payload)
        {
            var json = Newtonsoft.Json.JsonConvert.SerializeObject(payload);
            using (var content = new StringContent(json, Encoding.UTF8, "application/json"))
            {
                try
                {
                    var resp = await http.PostAsync(url, content);
                    resp.EnsureSuccessStatusCode();
                    return true;
                }
                catch
                {
                    return false;
                }
            }
        }

        

        private static string GetLocalIPv4()
        {
            try
            {
                var host = System.Net.Dns.GetHostEntry(System.Net.Dns.GetHostName());
                foreach (var ip in host.AddressList)
                {
                    if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                        return ip.ToString();
                }
            }
            catch { }
            return null;
        }

        

        private void EnsureSocketJoined()
        {
            try
            {
                if (!useSocketIO || socket == null) return;
                if (!socket.Connected) return;
                _ = socket.EmitAsync("join", new { guid = clientGuid.ToString() });
            }
            catch { }
        }

        private void SetupSocketHandlers()
        {
            if (!useSocketIO || socket == null) return;
            socket.OnConnected += (sender, e) => { try { Console.WriteLine("[socket] connected"); } catch { } EnsureSocketJoined(); };
            socket.OnDisconnected += (sender, reason) => { try { Console.WriteLine($"[socket] disconnected: {reason}"); } catch { } };
            socket.OnError += (sender, err) => { try { Console.WriteLine($"[socket] error: {err}"); } catch { } };
            socket.OnReconnectAttempt += (sender, attempt) => { try { Console.WriteLine($"[socket] reconnect attempt {attempt}"); } catch { } };
            socket.On("joined", (resp) => { try { Console.WriteLine($"[socket] joined ack: {resp}"); } catch { } });
            socket.On("mouse", async (resp) =>
            {
                try
                {
                    try { Console.WriteLine($"[socket] mouse raw: {resp}"); AppendLog($"[socket] mouse raw: {resp}"); } catch { }
                    var raw = resp.GetValue<JToken>(0)?.ToString();
                    if (!string.IsNullOrWhiteSpace(raw)) commandProcessor.TryProcess(raw);
                }
                catch { }
            });

            // Command channel: expects { type: "mouse", action: "move"|"click", x, y, button? }
            socket.On("command", async (resp) =>
            {
                try
                {
                    try { Console.WriteLine($"[socket] command raw: {resp}"); AppendLog($"[socket] command raw: {resp}"); } catch { }
                    var raw = resp.GetValue<JToken>(0)?.ToString();
                    if (!string.IsNullOrWhiteSpace(raw)) commandProcessor.TryProcess(raw);
                }
                catch { }
            });
        }

        [DllImport("kernel32.dll")]
        private static extern bool AllocConsole();

        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);

        private const int ATTACH_PARENT_PROCESS = -1;

        private static void EnsureConsole()
        {
            if (consoleReady) return;
            try
            {
                // Intenta adjuntar a consola del proceso padre; si falla, crea nueva
                if (!AttachConsole(ATTACH_PARENT_PROCESS))
                {
                    AllocConsole();
                }
                consoleReady = true;
                Console.WriteLine("[console] ready");
            }
            catch { }
        }

        private void AppendLog(string text)
        {
            try
            {
                if (this.IsHandleCreated)
                {
                    this.BeginInvoke((Action)(() =>
                    {
                        if (logBox == null) return;
                        var time = DateTime.Now.ToString("HH:mm:ss");
                        logBox.AppendText($"[{time}] {text}\r\n");
                        logBox.ScrollToCaret();
                    }));
                }
            }
            catch { }
        }

        

        private void Form1_Shown(object sender, EventArgs e)
        {
            EnsureSocketJoined();
        }

        private void btnView_Click(object sender, EventArgs e)
        {
            try
            {
                var url = $"{serverBase}/clients/{clientGuid}";
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show("No se pudo abrir el navegador: " + ex.Message);
            }
        }
    }
}

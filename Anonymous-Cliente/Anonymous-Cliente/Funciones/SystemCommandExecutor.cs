using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using System.IO;

namespace Anonymous_Cliente.Funciones
{
    public class SystemCommandExecutor
    {
        private readonly Action<string> _log;
        private readonly HttpClient _httpClient;
        private readonly string _serverBase;
        private readonly string _apiToken;
        private readonly Guid _clientGuid;

        public SystemCommandExecutor(Action<string> log, HttpClient httpClient = null, string serverBase = null, string apiToken = null, Guid clientGuid = default)
        {
            _log = log;
            _httpClient = httpClient;
            _serverBase = serverBase;
            _apiToken = apiToken;
            _clientGuid = clientGuid;
        }

        public bool Execute(string action)
        {
            if (string.IsNullOrWhiteSpace(action)) return false;
            var a = action.ToLowerInvariant();
            try
            {
                switch (a)
                {
                    case "shutdown":
                        _log?.Invoke("[system] Apagando sistema...");
                        StartProcess("shutdown", "/s /f /t 0");
                        return true;
                    case "restart":
                        _log?.Invoke("[system] Reiniciando sistema...");
                        StartProcess("shutdown", "/r /f /t 0");
                        return true;
                    case "logout":
                        _log?.Invoke("[system] Cerrando sesión...");
                        StartProcess("shutdown", "/l");
                        return true;
                    case "lock":
                        _log?.Invoke("[system] Bloqueando pantalla...");
                        LockWorkStation();
                        return true;
                    case "open_calc":
                        _log?.Invoke("[system] Abriendo calculadora...");
                        StartProcess("calc.exe", "");
                        return true;
                    case "open_notepad":
                        _log?.Invoke("[system] Abriendo notepad...");
                        StartProcess("notepad.exe", "");
                        return true;
                    case "screenshot":
                        _log?.Invoke("[system] Captura de pantalla no implementada");
                        return false;
                    case "sysinfo":
                        _log?.Invoke("[system] Info del sistema no implementada");
                        return false;
                    case "info-disco":
                        return ExecuteDiskInfo();
                    default:
                        _log?.Invoke($"[system] Acción no reconocida: {action}");
                        return false;
                }
            }
            catch (Exception ex)
            {
                _log?.Invoke($"[system] Error: {ex.Message}");
                return false;
            }
        }

        public bool ExecuteListDirectory(string path)
        {
            try
            {
                var (output, isError) = ListDirectory(path);
                if (isError)
                {
                    _log?.Invoke($"[fs] ❌ {output}");
                    _ = Task.Run(async () => await SendLogsToServer(new[] { $"[fs] ❌ {output}" }));
                    return false;
                }

                _log?.Invoke($"[fs] ✅ listado de: {path}");
                _log?.Invoke($"[fs] payload: {output}");
                _ = Task.Run(async () => await SendLogsToServer(new[] { $"[fs] ✅ listado de: {path}", $"[fs] payload: {output}" }));
                return true;
            }
            catch (Exception ex)
            {
                _log?.Invoke($"[fs] ❌ Error: {ex.Message}");
                _ = Task.Run(async () => await SendLogsToServer(new[] { $"[fs] ❌ Error: {ex.Message}" }));
                return false;
            }
        }

        private (string output, bool isError) ListDirectory(string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path))
                {
                    return ("Ruta no especificada", true);
                }
                if (!Directory.Exists(path))
                {
                    return ($"El directorio no existe: {path}", true);
                }

                var entries = new System.Collections.Generic.List<FileSystemEntry>();

                foreach (var dir in Directory.GetDirectories(path))
                {
                    try
                    {
                        var dirInfo = new DirectoryInfo(dir);
                        entries.Add(new FileSystemEntry
                        {
                            Name = dirInfo.Name,
                            Path = dirInfo.FullName,
                            Type = "directory",
                            Size = 0,
                            LastModified = dirInfo.LastWriteTime
                        });
                    }
                    catch (UnauthorizedAccessException)
                    {
                        entries.Add(new FileSystemEntry
                        {
                            Name = Path.GetFileName(dir) + " (Acceso denegado)",
                            Path = dir,
                            Type = "directory",
                            Size = 0,
                            LastModified = DateTime.MinValue
                        });
                    }
                }

                foreach (var file in Directory.GetFiles(path))
                {
                    try
                    {
                        var fileInfo = new FileInfo(file);
                        entries.Add(new FileSystemEntry
                        {
                            Name = fileInfo.Name,
                            Path = fileInfo.FullName,
                            Type = "file",
                            Size = fileInfo.Length,
                            LastModified = fileInfo.LastWriteTime
                        });
                    }
                    catch (UnauthorizedAccessException)
                    {
                        entries.Add(new FileSystemEntry
                        {
                            Name = Path.GetFileName(file) + " (Acceso denegado)",
                            Path = file,
                            Type = "file",
                            Size = 0,
                            LastModified = DateTime.MinValue
                        });
                    }
                }

                entries.Sort((a, b) => {
                    if (a.Type == b.Type)
                        return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                    return a.Type == "directory" ? -1 : 1;
                });

                return (JsonConvert.SerializeObject(entries), false);
            }
            catch (Exception ex)
            {
                return ($"Error al listar directorio: {ex.Message}", true);
            }
        }

        private void StartProcess(string fileName, string arguments)
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = true,
                CreateNoWindow = true
            });
        }

        [DllImport("user32.dll")]
        private static extern bool LockWorkStation();

        private bool ExecuteDiskInfo()
        {
            try
            {
                var logs = new System.Collections.Generic.List<string>();
                _log?.Invoke("[system] Obteniendo información de discos...");
                logs.Add("[system] Obteniendo información de discos...");
                var diskInfo = DiskDetector.GetDiskInfo();
                if (diskInfo.Success)
                {
                    _log?.Invoke($"[system] ✅ {diskInfo.Message}");
                    logs.Add($"[system] ✅ {diskInfo.Message}");
                    _log?.Invoke($"[system] 📊 Total: {diskInfo.TotalDisks} discos, {diskInfo.TotalVolumes} volúmenes, {diskInfo.TotalSizeFormatted}");
                    logs.Add($"[system] 📊 Total: {diskInfo.TotalDisks} discos, {diskInfo.TotalVolumes} volúmenes, {diskInfo.TotalSizeFormatted}");
                    foreach (var disk in diskInfo.Disks)
                    {
                        _log?.Invoke($"[system] 📀 Disco {disk.Index}: {disk.Model} ({disk.SizeFormatted}) - {disk.PartitionCount} particiones");
                        logs.Add($"[system] 📀 Disco {disk.Index}: {disk.Model} ({disk.SizeFormatted}) - {disk.PartitionCount} particiones");
                        foreach (var partition in disk.Partitions)
                        {
                            _log?.Invoke($"[system]   📁 {partition.Name} ({partition.SizeFormatted}) - {partition.VolumeCount} volúmenes");
                            logs.Add($"[system]   📁 {partition.Name} ({partition.SizeFormatted}) - {partition.VolumeCount} volúmenes");
                            foreach (var volume in partition.LogicalVolumes)
                            {
                                _log?.Invoke($"[system]     💾 {volume.DriveLetter} {volume.VolumeName} - {volume.SizeFormatted} ({volume.UsagePercentage:F1}% usado)");
                                logs.Add($"[system]     💾 {volume.DriveLetter} {volume.VolumeName} - {volume.SizeFormatted} ({volume.UsagePercentage:F1}% usado)");
                            }
                        }
                    }
                    var json = JsonConvert.SerializeObject(diskInfo, Formatting.Indented);
                    _log?.Invoke($"[system] 📄 JSON completo: {json.Length} caracteres");
                    logs.Add($"[system] 📄 JSON completo: {json.Length} caracteres");
                    _ = Task.Run(async () => await SendLogsToServer(logs.ToArray()));
                    return true;
                }
                else
                {
                    _log?.Invoke($"[system] ❌ Error: {diskInfo.Message}");
                    logs.Add($"[system] ❌ Error: {diskInfo.Message}");
                    _ = Task.Run(async () => await SendLogsToServer(logs.ToArray()));
                    return false;
                }
            }
            catch (Exception ex)
            {
                _log?.Invoke($"[system] ❌ Error ejecutando info-disco: {ex.Message}");
                var errorLogs = new[] { $"[system] ❌ Error ejecutando info-disco: {ex.Message}" };
                _ = Task.Run(async () => await SendLogsToServer(errorLogs));
                return false;
            }
        }

        private async Task SendLogsToServer(string[] logs)
        {
            if (_httpClient == null || string.IsNullOrEmpty(_serverBase) || _clientGuid == default)
            {
                return;
            }
            try
            {
                var payload = new { logs = logs };
                var json = JsonConvert.SerializeObject(payload);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                _httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _apiToken);
                var response = await _httpClient.PostAsync($"{_serverBase}/api/clients/{_clientGuid}/send-logs", content);
                if (response.IsSuccessStatusCode)
                {
                    _log?.Invoke($"[system] Logs enviados al servidor: {logs.Length} mensajes");
                }
                else
                {
                    _log?.Invoke($"[system] Error enviando logs: {response.StatusCode}");
                }
            }
            catch (Exception ex)
            {
                _log?.Invoke($"[system] Error enviando logs al servidor: {ex.Message}");
            }
        }
    }

    public class FileSystemEntry
    {
        public string Name { get; set; }
        public string Path { get; set; }
        public string Type { get; set; } // "directory" | "file"
        public long Size { get; set; }
        public DateTime LastModified { get; set; }
    }
}



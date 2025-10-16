using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using SocketIOClient;

namespace Anonymous_Cliente.Funciones
{
    public class FrameStreamer
    {
        private readonly HttpClient _httpClient;
        private readonly string _serverBase;
        private readonly string _apiToken;
        private readonly bool _useSocketIO;
        private readonly SocketIOClient.SocketIO _socket;
        private readonly int _jpegQuality;
        private readonly int _targetWidth;

        public FrameStreamer(HttpClient httpClient,
                             string serverBase,
                             string apiToken,
                             bool useSocketIO,
                             SocketIOClient.SocketIO socket,
                             int jpegQuality,
                             int targetWidth)
        {
            _httpClient = httpClient;
            _serverBase = serverBase?.TrimEnd('/') ?? "";
            _apiToken = apiToken;
            _useSocketIO = useSocketIO;
            _socket = socket;
            _jpegQuality = jpegQuality;
            _targetWidth = targetWidth;
        }

        public async Task<bool> SendFrameAsync(Guid clientGuid)
        {
            using (var bmp = CapturePrimaryScreen())
            {
                Bitmap frame = bmp;
                bool resized = false;
                if (_targetWidth > 0 && bmp.Width > _targetWidth)
                {
                    int newW = _targetWidth;
                    int newH = (int)(bmp.Height * (_targetWidth / (double)bmp.Width));
                    frame = new Bitmap(bmp, new Size(newW, newH));
                    resized = true;
                }

                int outW = resized ? frame.Width : bmp.Width;
                int outH = resized ? frame.Height : bmp.Height;

                byte[] jpeg = EncodeJpeg(frame, _jpegQuality);
                if (resized) frame.Dispose();
                string base64 = Convert.ToBase64String(jpeg);

                var payload = new
                {
                    guid = clientGuid.ToString(),
                    frame = base64,
                    width = outW,
                    height = outH
                };

                if (_useSocketIO && _socket != null && _socket.Connected)
                {
                    await _socket.EmitAsync("frame", payload);
                    return true;
                }
                else
                {
                    var url = _serverBase + "/api/frame";
                    var json = Newtonsoft.Json.JsonConvert.SerializeObject(payload);
                    using (var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"))
                    {
                        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiToken);
                        var resp = await _httpClient.PostAsync(url, content);
                        resp.EnsureSuccessStatusCode();
                        return true;
                    }
                }
            }
        }

        private static Bitmap CapturePrimaryScreen()
        {
            int w = GetSystemMetrics(0);
            int h = GetSystemMetrics(1);
            var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.CopyFromScreen(0, 0, 0, 0, bmp.Size, CopyPixelOperation.SourceCopy);
            }
            return bmp;
        }

        private static byte[] EncodeJpeg(Image image, int quality)
        {
            using (var ms = new MemoryStream())
            {
                var encoder = GetEncoder(ImageFormat.Jpeg);
                var encParams = new EncoderParameters(1);
                encParams.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                image.Save(ms, encoder, encParams);
                return ms.ToArray();
            }
        }

        private static ImageCodecInfo GetEncoder(ImageFormat format)
        {
            var codecs = ImageCodecInfo.GetImageDecoders();
            foreach (var c in codecs)
                if (c.FormatID == format.Guid) return c;
            throw new InvalidOperationException("JPEG codec no encontrado");
        }

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);
    }
}

using System;
using System.Runtime.InteropServices;

namespace Anonymous_Cliente.Funciones
{
    public class MouseController
    {
        public void MoveNormalized(double normX, double normY)
        {
            int w = GetSystemMetrics(0);
            int h = GetSystemMetrics(1);
            int x = (int)Math.Max(0, Math.Min(w - 1, Math.Round(normX * w)));
            int y = (int)Math.Max(0, Math.Min(h - 1, Math.Round(normY * h)));
            SetCursorPos(x, y);
        }

        public void Click(string button, double normX, double normY)
        {
            int w = GetSystemMetrics(0);
            int h = GetSystemMetrics(1);
            int x = (int)Math.Max(0, Math.Min(w - 1, Math.Round(normX * w)));
            int y = (int)Math.Max(0, Math.Min(h - 1, Math.Round(normY * h)));
            SetCursorPos(x, y);
            if (string.Equals(button, "right", StringComparison.OrdinalIgnoreCase))
            {
                mouse_event(MOUSEEVENTF_RIGHTDOWN, (uint)x, (uint)y, 0, UIntPtr.Zero);
                mouse_event(MOUSEEVENTF_RIGHTUP, (uint)x, (uint)y, 0, UIntPtr.Zero);
            }
            else
            {
                mouse_event(MOUSEEVENTF_LEFTDOWN, (uint)x, (uint)y, 0, UIntPtr.Zero);
                mouse_event(MOUSEEVENTF_LEFTUP, (uint)x, (uint)y, 0, UIntPtr.Zero);
            }
        }

        [DllImport("user32.dll")]
        private static extern bool SetCursorPos(int X, int Y);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll")]
        private static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, UIntPtr dwExtraInfo);

        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP = 0x0004;
        private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
    }
}

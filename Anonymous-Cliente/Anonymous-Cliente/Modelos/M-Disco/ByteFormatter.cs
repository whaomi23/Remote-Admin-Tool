using System;

namespace Anonymous_Cliente.Modelos.M_Disco
{
    /// <summary>
    /// Utilidades para formateo de bytes
    /// </summary>
    public static class ByteFormatter
    {
        /// <summary>
        /// Convierte bytes a formato legible (KB, MB, GB, TB)
        /// </summary>
        public static string FormatBytes(ulong bytes)
        {
            if (bytes == 0) return "0 B";
            
            string[] suffixes = { "B", "KB", "MB", "GB", "TB", "PB" };
            int counter = 0;
            decimal number = bytes;
            
            while (Math.Round(number / 1024) >= 1)
            {
                number /= 1024;
                counter++;
            }
            
            return $"{number:n1} {suffixes[counter]}";
        }
        
        /// <summary>
        /// Convierte bytes a formato legible con precisión personalizada
        /// </summary>
        public static string FormatBytes(ulong bytes, int decimalPlaces)
        {
            if (bytes == 0) return "0 B";
            
            string[] suffixes = { "B", "KB", "MB", "GB", "TB", "PB" };
            int counter = 0;
            decimal number = bytes;
            
            while (Math.Round(number / 1024) >= 1)
            {
                number /= 1024;
                counter++;
            }
            
            return $"{number.ToString($"n{decimalPlaces}")} {suffixes[counter]}";
        }
    }
}

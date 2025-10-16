using System;
using System.Collections.Generic;

namespace Anonymous_Cliente.Modelos.M_Disco
{
    /// <summary>
    /// Información de un volumen lógico
    /// </summary>
    public class LogicalVolumeInfo
    {
        public string DriveLetter { get; set; } = string.Empty;       // e.g., "C:"
        public string FileSystem { get; set; } = string.Empty;        // e.g., "NTFS"
        public ulong FreeSpace { get; set; }
        public ulong SizeBytes { get; set; }
        public string VolumeName { get; set; } = string.Empty;
        public string VolumeSerialNumber { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        
        /// <summary>
        /// Tamaño del volumen en formato legible
        /// </summary>
        public string SizeFormatted => ByteFormatter.FormatBytes(SizeBytes);
        
        /// <summary>
        /// Espacio libre en formato legible
        /// </summary>
        public string FreeSpaceFormatted => ByteFormatter.FormatBytes(FreeSpace);
        
        /// <summary>
        /// Porcentaje de espacio usado
        /// </summary>
        public double UsagePercentage => SizeBytes > 0 ? ((double)(SizeBytes - FreeSpace) / SizeBytes) * 100 : 0;
        
        /// <summary>
        /// Espacio usado en formato legible
        /// </summary>
        public string UsedSpaceFormatted => ByteFormatter.FormatBytes(SizeBytes - FreeSpace);
    }
}

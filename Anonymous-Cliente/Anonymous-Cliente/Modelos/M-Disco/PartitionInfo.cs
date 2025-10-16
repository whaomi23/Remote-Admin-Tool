using System;
using System.Collections.Generic;

namespace Anonymous_Cliente.Modelos.M_Disco
{
    /// <summary>
    /// Información de una partición
    /// </summary>
    public class PartitionInfo
    {
        public string Name { get; set; } = string.Empty;              // e.g., Disk #0, Partition #1
        public ulong SizeBytes { get; set; }
        public string Type { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public List<LogicalVolumeInfo> LogicalVolumes { get; set; } = new List<LogicalVolumeInfo>();
        
        /// <summary>
        /// Tamaño de la partición en formato legible
        /// </summary>
        public string SizeFormatted => ByteFormatter.FormatBytes(SizeBytes);
        
        /// <summary>
        /// Número de volúmenes lógicos en esta partición
        /// </summary>
        public int VolumeCount => LogicalVolumes?.Count ?? 0;
    }
}

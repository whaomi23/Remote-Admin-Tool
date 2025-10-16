using System;
using System.Collections.Generic;

namespace Anonymous_Cliente.Modelos.M_Disco
{
    /// <summary>
    /// Información de un disco físico
    /// </summary>
    public class DiskInfo
    {
        public string Model { get; set; } = string.Empty;
        public string InterfaceType { get; set; } = string.Empty;
        public ulong SizeBytes { get; set; }
        public uint Index { get; set; }
        public string PNPDeviceID { get; set; } = string.Empty;
        public string SerialNumber { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public List<PartitionInfo> Partitions { get; set; } = new List<PartitionInfo>();
        
        /// <summary>
        /// Tamaño del disco en formato legible (GB, TB, etc.)
        /// </summary>
        public string SizeFormatted => ByteFormatter.FormatBytes(SizeBytes);
        
        /// <summary>
        /// Número total de particiones
        /// </summary>
        public int PartitionCount => Partitions?.Count ?? 0;
    }
}

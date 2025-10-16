using System;
using System.Collections.Generic;

namespace Anonymous_Cliente.Modelos.M_Disco
{
    /// <summary>
    /// Respuesta completa de información de discos
    /// </summary>
    public class DiskInfoResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public List<DiskInfo> Disks { get; set; } = new List<DiskInfo>();
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public string MachineName { get; set; } = string.Empty;
        
        /// <summary>
        /// Número total de discos
        /// </summary>
        public int TotalDisks => Disks?.Count ?? 0;
        
        /// <summary>
        /// Número total de volúmenes lógicos
        /// </summary>
        public int TotalVolumes
        {
            get
            {
                if (Disks == null) return 0;
                int count = 0;
                foreach (var disk in Disks)
                {
                    foreach (var partition in disk.Partitions)
                    {
                        count += partition.LogicalVolumes.Count;
                    }
                }
                return count;
            }
        }
        
        /// <summary>
        /// Tamaño total de todos los discos
        /// </summary>
        public ulong TotalSizeBytes
        {
            get
            {
                if (Disks == null) return 0;
                ulong total = 0;
                foreach (var disk in Disks)
                {
                    total += disk.SizeBytes;
                }
                return total;
            }
        }
        
        /// <summary>
        /// Tamaño total en formato legible
        /// </summary>
        public string TotalSizeFormatted => ByteFormatter.FormatBytes(TotalSizeBytes);
    }
}

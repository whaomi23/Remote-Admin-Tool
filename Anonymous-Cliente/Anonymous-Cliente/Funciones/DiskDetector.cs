using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Management;
using Anonymous_Cliente.Modelos.M_Disco;

namespace Anonymous_Cliente.Funciones
{
    /// <summary>
    /// Detector de información de discos físicos, particiones y volúmenes lógicos
    /// </summary>
    public static class DiskDetector
    {
        private static readonly object _lock = new object();
        private static DiskInfoResponse _cachedResponse;
        private static DateTime _cacheTimestamp;
        private static readonly TimeSpan _cacheExpiry = TimeSpan.FromMinutes(5); // Cache por 5 minutos

        /// <summary>
        /// Obtiene información completa de todos los discos del sistema
        /// </summary>
        /// <returns>Respuesta con información de discos</returns>
        public static DiskInfoResponse GetDiskInfo()
        {
            lock (_lock)
            {
                // Verificar cache
                if (_cachedResponse != null && 
                    DateTime.UtcNow - _cacheTimestamp < _cacheExpiry)
                {
                    return _cachedResponse;
                }

                var response = new DiskInfoResponse
                {
                    MachineName = Environment.MachineName,
                    Timestamp = DateTime.UtcNow
                };

                try
                {
                    response.Disks = GetPhysicalDisks();
                    response.Success = true;
                    response.Message = $"Se encontraron {response.TotalDisks} discos con {response.TotalVolumes} volúmenes";
                    
                    // Actualizar cache
                    _cachedResponse = response;
                    _cacheTimestamp = DateTime.UtcNow;
                }
                catch (Exception ex)
                {
                    response.Success = false;
                    response.Message = $"Error al obtener información de discos: {ex.Message}";
                    Debug.WriteLine($"[DiskDetector] Error: {ex}");
                }

                return response;
            }
        }

        /// <summary>
        /// Obtiene la lista de discos físicos con sus particiones y volúmenes
        /// </summary>
        /// <returns>Lista de discos físicos</returns>
        private static List<DiskInfo> GetPhysicalDisks()
        {
            var disks = new List<DiskInfo>();

            try
            {
                // 1) Enumerar discos físicos usando WMI
                using (var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_DiskDrive"))
                {
                    foreach (ManagementObject disk in searcher.Get())
                    {
                        try
                        {
                            var diskInfo = CreateDiskInfo(disk);
                            if (diskInfo != null)
                            {
                                // 2) Obtener particiones asociadas
                                diskInfo.Partitions = GetPartitionsForDisk(disk);
                                disks.Add(diskInfo);
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine($"[DiskDetector] Error procesando disco {disk["DeviceID"]}: {ex.Message}");
                            // Continuar con el siguiente disco
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[DiskDetector] Error en consulta WMI: {ex.Message}");
                throw;
            }

            return disks;
        }

        /// <summary>
        /// Crea un objeto DiskInfo a partir de un ManagementObject
        /// </summary>
        private static DiskInfo CreateDiskInfo(ManagementObject disk)
        {
            try
            {
                return new DiskInfo
                {
                    Model = GetSafeString(disk["Model"]),
                    InterfaceType = GetSafeString(disk["InterfaceType"]),
                    PNPDeviceID = GetSafeString(disk["PNPDeviceID"]),
                    SerialNumber = GetSafeString(disk["SerialNumber"]),
                    Status = GetSafeString(disk["Status"]),
                    SizeBytes = GetSafeUlong(disk["Size"]),
                    Index = GetSafeUint(disk["Index"])
                };
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[DiskDetector] Error creando DiskInfo: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Obtiene las particiones asociadas a un disco físico
        /// </summary>
        private static List<PartitionInfo> GetPartitionsForDisk(ManagementObject disk)
        {
            var partitions = new List<PartitionInfo>();
            
            try
            {
                string diskDeviceId = GetSafeString(disk["DeviceID"]);
                if (string.IsNullOrEmpty(diskDeviceId)) return partitions;

                // Consulta asociativa para obtener particiones
                var query = $"ASSOCIATORS OF {{Win32_DiskDrive.DeviceID='{diskDeviceId}'}} WHERE AssocClass = Win32_DiskDriveToDiskPartition";
                
                using (var partSearcher = new ManagementObjectSearcher(query))
                {
                    foreach (ManagementObject partition in partSearcher.Get())
                    {
                        try
                        {
                            var partitionInfo = CreatePartitionInfo(partition);
                            if (partitionInfo != null)
                            {
                                // 3) Obtener volúmenes lógicos para esta partición
                                partitionInfo.LogicalVolumes = GetLogicalVolumesForPartition(partition);
                                partitions.Add(partitionInfo);
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine($"[DiskDetector] Error procesando partición {partition["DeviceID"]}: {ex.Message}");
                            // Continuar con la siguiente partición
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[DiskDetector] Error obteniendo particiones: {ex.Message}");
            }

            return partitions;
        }

        /// <summary>
        /// Crea un objeto PartitionInfo a partir de un ManagementObject
        /// </summary>
        private static PartitionInfo CreatePartitionInfo(ManagementObject partition)
        {
            try
            {
                return new PartitionInfo
                {
                    Name = GetSafeString(partition["Name"]),
                    SizeBytes = GetSafeUlong(partition["Size"]),
                    Type = GetSafeString(partition["Type"]),
                    Status = GetSafeString(partition["Status"])
                };
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[DiskDetector] Error creando PartitionInfo: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Obtiene los volúmenes lógicos asociados a una partición
        /// </summary>
        private static List<LogicalVolumeInfo> GetLogicalVolumesForPartition(ManagementObject partition)
        {
            var volumes = new List<LogicalVolumeInfo>();
            
            try
            {
                string partitionDeviceId = GetSafeString(partition["DeviceID"]);
                if (string.IsNullOrEmpty(partitionDeviceId)) return volumes;

                // Consulta asociativa para obtener volúmenes lógicos
                var query = $"ASSOCIATORS OF {{Win32_DiskPartition.DeviceID='{partitionDeviceId}'}} WHERE AssocClass = Win32_LogicalDiskToPartition";
                
                using (var volumeSearcher = new ManagementObjectSearcher(query))
                {
                    foreach (ManagementObject volume in volumeSearcher.Get())
                    {
                        try
                        {
                            var volumeInfo = CreateLogicalVolumeInfo(volume);
                            if (volumeInfo != null)
                            {
                                volumes.Add(volumeInfo);
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine($"[DiskDetector] Error procesando volumen {volume["DeviceID"]}: {ex.Message}");
                            // Continuar con el siguiente volumen
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[DiskDetector] Error obteniendo volúmenes lógicos: {ex.Message}");
            }

            return volumes;
        }

        /// <summary>
        /// Crea un objeto LogicalVolumeInfo a partir de un ManagementObject
        /// </summary>
        private static LogicalVolumeInfo CreateLogicalVolumeInfo(ManagementObject volume)
        {
            try
            {
                return new LogicalVolumeInfo
                {
                    DriveLetter = GetSafeString(volume["DeviceID"]),
                    FileSystem = GetSafeString(volume["FileSystem"]),
                    FreeSpace = GetSafeUlong(volume["FreeSpace"]),
                    SizeBytes = GetSafeUlong(volume["Size"]),
                    VolumeName = GetSafeString(volume["VolumeName"]),
                    VolumeSerialNumber = GetSafeString(volume["VolumeSerialNumber"]),
                    Description = GetSafeString(volume["Description"])
                };
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[DiskDetector] Error creando LogicalVolumeInfo: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Obtiene una cadena de forma segura desde un objeto WMI
        /// </summary>
        private static string GetSafeString(object value)
        {
            try
            {
                return value?.ToString()?.Trim() ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// Obtiene un ulong de forma segura desde un objeto WMI
        /// </summary>
        private static ulong GetSafeUlong(object value)
        {
            try
            {
                if (value == null) return 0;
                
                // Intentar conversión directa
                if (value is ulong ulongValue) return ulongValue;
                
                // Intentar conversión desde string
                if (value is string stringValue && ulong.TryParse(stringValue, out ulong parsed))
                    return parsed;
                
                // Intentar conversión desde otros tipos numéricos
                return Convert.ToUInt64(value);
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>
        /// Obtiene un uint de forma segura desde un objeto WMI
        /// </summary>
        private static uint GetSafeUint(object value)
        {
            try
            {
                if (value == null) return 0;
                
                // Intentar conversión directa
                if (value is uint uintValue) return uintValue;
                
                // Intentar conversión desde string
                if (value is string stringValue && uint.TryParse(stringValue, out uint parsed))
                    return parsed;
                
                // Intentar conversión desde otros tipos numéricos
                return Convert.ToUInt32(value);
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>
        /// Limpia el cache de información de discos
        /// </summary>
        public static void ClearCache()
        {
            lock (_lock)
            {
                _cachedResponse = null;
                _cacheTimestamp = DateTime.MinValue;
            }
        }

        /// <summary>
        /// Método de prueba para mostrar información en consola
        /// </summary>
        public static void PrintDiskInfo()
        {
            try
            {
                var response = GetDiskInfo();
                
                Console.WriteLine($"=== INFORMACIÓN DE DISCOS - {response.MachineName} ===");
                Console.WriteLine($"Timestamp: {response.Timestamp:yyyy-MM-dd HH:mm:ss}");
                Console.WriteLine($"Total Discos: {response.TotalDisks}");
                Console.WriteLine($"Total Volúmenes: {response.TotalVolumes}");
                Console.WriteLine($"Tamaño Total: {response.TotalSizeFormatted}");
                Console.WriteLine();

                foreach (var disk in response.Disks)
                {
                    Console.WriteLine($"📀 DISCO {disk.Index}: {disk.Model}");
                    Console.WriteLine($"   Interface: {disk.InterfaceType}");
                    Console.WriteLine($"   Tamaño: {disk.SizeFormatted}");
                    Console.WriteLine($"   Estado: {disk.Status}");
                    Console.WriteLine($"   Particiones: {disk.PartitionCount}");
                    
                    if (!string.IsNullOrEmpty(disk.SerialNumber))
                        Console.WriteLine($"   Serial: {disk.SerialNumber}");
                    
                    Console.WriteLine();

                    foreach (var partition in disk.Partitions)
                    {
                        Console.WriteLine($"   📁 PARTICION: {partition.Name}");
                        Console.WriteLine($"      Tamaño: {partition.SizeFormatted}");
                        Console.WriteLine($"      Tipo: {partition.Type}");
                        Console.WriteLine($"      Estado: {partition.Status}");
                        Console.WriteLine($"      Volúmenes: {partition.VolumeCount}");
                        Console.WriteLine();

                        foreach (var volume in partition.LogicalVolumes)
                        {
                            Console.WriteLine($"      💾 VOLUMEN: {volume.DriveLetter}");
                            Console.WriteLine($"         Nombre: {volume.VolumeName}");
                            Console.WriteLine($"         Sistema: {volume.FileSystem}");
                            Console.WriteLine($"         Tamaño: {volume.SizeFormatted}");
                            Console.WriteLine($"         Libre: {volume.FreeSpaceFormatted}");
                            Console.WriteLine($"         Usado: {volume.UsedSpaceFormatted} ({volume.UsagePercentage:F1}%)");
                            
                            if (!string.IsNullOrEmpty(volume.VolumeSerialNumber))
                                Console.WriteLine($"         Serial: {volume.VolumeSerialNumber}");
                            
                            Console.WriteLine();
                        }
                    }
                    
                    Console.WriteLine(new string('-', 60));
                    Console.WriteLine();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al imprimir información de discos: {ex.Message}");
            }
        }
    }
}

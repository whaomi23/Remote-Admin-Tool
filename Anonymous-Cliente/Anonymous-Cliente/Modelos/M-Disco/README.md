# 📀 M-Disco - Modelos de Información de Discos

Esta carpeta contiene todos los modelos relacionados con la información de discos del sistema.

## 📁 Estructura de Archivos

### 🗂️ Modelos Principales

- **`DiskInfo.cs`** - Información de discos físicos
- **`PartitionInfo.cs`** - Información de particiones
- **`LogicalVolumeInfo.cs`** - Información de volúmenes lógicos
- **`DiskInfoResponse.cs`** - Respuesta completa con metadatos
- **`ByteFormatter.cs`** - Utilidades para formateo de bytes

## 🔧 Características

### DiskInfo
- Modelo, interfaz, tamaño, índice
- Número de serie, estado
- Lista de particiones asociadas
- Propiedades calculadas (tamaño formateado, conteo)

### PartitionInfo
- Nombre, tamaño, tipo, estado
- Lista de volúmenes lógicos
- Propiedades calculadas (tamaño formateado, conteo)

### LogicalVolumeInfo
- Letra de unidad, sistema de archivos
- Espacio libre, tamaño total
- Nombre del volumen, número de serie
- Propiedades calculadas (porcentaje usado, espacios formateados)

### DiskInfoResponse
- Respuesta completa con metadatos
- Estadísticas totales (discos, volúmenes, tamaños)
- Timestamp y nombre de máquina
- Propiedades calculadas para resúmenes

### ByteFormatter
- Conversión de bytes a formato legible (KB, MB, GB, TB, PB)
- Precisión personalizable
- Métodos estáticos para fácil uso

## 🚀 Uso

```csharp
using Anonymous_Cliente.Modelos.M_Disco;

// Obtener información de discos
var diskInfo = DiskDetector.GetDiskInfo();

// Acceder a propiedades formateadas
foreach (var disk in diskInfo.Disks)
{
    Console.WriteLine($"Disco: {disk.Model} ({disk.SizeFormatted})");
    
    foreach (var partition in disk.Partitions)
    {
        Console.WriteLine($"  Partición: {partition.Name} ({partition.SizeFormatted})");
        
        foreach (var volume in partition.LogicalVolumes)
        {
            Console.WriteLine($"    Volumen: {volume.DriveLetter} - {volume.UsagePercentage:F1}% usado");
        }
    }
}

// Formatear bytes manualmente
string size = ByteFormatter.FormatBytes(1073741824); // "1.0 GB"
```

## 📊 Información Obtenida

- **Discos físicos**: Modelo, interfaz, tamaño, serial, estado
- **Particiones**: Nombre, tamaño, tipo, estado
- **Volúmenes lógicos**: Letra, sistema de archivos, espacio libre/usado, porcentaje
- **Estadísticas**: Totales, tamaños formateados, conteos

## 🔗 Integración

Estos modelos se utilizan en:
- `DiskDetector.cs` - Para obtener información del sistema
- `SystemCommandExecutor.cs` - Para el comando `info-disco`
- Dashboard del servidor - Para mostrar información de discos

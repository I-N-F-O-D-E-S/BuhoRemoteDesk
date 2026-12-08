namespace BuhoRemoteDesk.Core.Models;

/// <summary>
/// Representa el inventario completo de hardware, sistema operativo, red y monitores de una PC.
/// </summary>
public sealed class PcSystemInfo
{
    public DateTimeOffset CollectedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string SessionId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string MachineName { get; set; } = string.Empty;
    public string DomainOrWorkgroup { get; set; } = string.Empty;
    public string CurrentUser { get; set; } = string.Empty;
    public bool Is64BitOperatingSystem { get; set; }
    public bool Is64BitProcess { get; set; }

    public string OsName { get; set; } = string.Empty;
    public string OsVersion { get; set; } = string.Empty;
    public string OsArchitecture { get; set; } = string.Empty;
    public string OsBuildNumber { get; set; } = string.Empty;
    public DateTimeOffset? LastBootTimeUtc { get; set; }
    public string UptimeFormatted { get; set; } = string.Empty;

    public ProcessorInfo Processor { get; set; } = new();
    public MemoryInfo Memory { get; set; } = new();
    public MotherboardInfo Motherboard { get; set; } = new();
    public List<GpuInfo> Gpus { get; set; } = [];
    public List<DiskInfo> Disks { get; set; } = [];
    public List<NetworkAdapterInfo> NetworkInterfaces { get; set; } = [];
    public List<MonitorInfo> Monitors { get; set; } = [];
}

public sealed class ProcessorInfo
{
    public string Name { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = string.Empty;
    public int PhysicalCores { get; set; }
    public int LogicalProcessors { get; set; }
    public uint MaxClockSpeedMhz { get; set; }
    public string Architecture { get; set; } = string.Empty;
}

public sealed class MemoryInfo
{
    public ulong TotalPhysicalBytes { get; set; }
    public ulong AvailablePhysicalBytes { get; set; }
    public ulong UsedPhysicalBytes { get; set; }
    public double UsagePercentage { get; set; }
    public List<MemoryModuleInfo> Modules { get; set; } = [];
}

public sealed class MemoryModuleInfo
{
    public string BankLabel { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = string.Empty;
    public ulong CapacityBytes { get; set; }
    public uint SpeedMhz { get; set; }
}

public sealed class MotherboardInfo
{
    public string Manufacturer { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string SerialNumber { get; set; } = string.Empty;
    public string BiosVendor { get; set; } = string.Empty;
    public string BiosVersion { get; set; } = string.Empty;
    public string BiosReleaseDate { get; set; } = string.Empty;
}

public sealed class GpuInfo
{
    public string Name { get; set; } = string.Empty;
    public string DriverVersion { get; set; } = string.Empty;
    public ulong AdapterRamBytes { get; set; }
    public string CurrentResolution { get; set; } = string.Empty;
}

public sealed class DiskInfo
{
    public string Name { get; set; } = string.Empty;
    public string VolumeLabel { get; set; } = string.Empty;
    public string DriveType { get; set; } = string.Empty;
    public string FileSystem { get; set; } = string.Empty;
    public long TotalSizeBytes { get; set; }
    public long FreeSpaceBytes { get; set; }
    public long UsedSpaceBytes { get; set; }
    public double UsagePercentage { get; set; }
}

public sealed class NetworkAdapterInfo
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string InterfaceType { get; set; } = string.Empty;
    public string OperationalStatus { get; set; } = string.Empty;
    public string MacAddress { get; set; } = string.Empty;
    public List<string> IPv4Addresses { get; set; } = [];
    public List<string> IPv6Addresses { get; set; } = [];
    public long SpeedMbps { get; set; }
}

public sealed class MonitorInfo
{
    public string DeviceName { get; set; } = string.Empty;
    public bool IsPrimary { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public int BitsPerPixel { get; set; }
}

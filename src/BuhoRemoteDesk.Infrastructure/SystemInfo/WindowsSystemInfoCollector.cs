using System.Management;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using BuhoRemoteDesk.Core.Interfaces;
using BuhoRemoteDesk.Core.Models;

namespace BuhoRemoteDesk.Infrastructure.SystemInfo;

/// <summary>
/// Recolecta información completa de hardware, sistema operativo, discos, red y monitores en Windows usando WMI y APIs nativas de .NET.
/// </summary>
public sealed class WindowsSystemInfoCollector : ISystemInfoCollector
{
    public Task<PcSystemInfo> CollectAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        return Task.Run(() => CollectInternal(sessionId, cancellationToken), cancellationToken);
    }

    private static PcSystemInfo CollectInternal(string sessionId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var info = new PcSystemInfo
        {
            CollectedAtUtc = DateTimeOffset.UtcNow,
            SessionId = sessionId,
            MachineName = Environment.MachineName,
            CurrentUser = $"{Environment.UserDomainName}\\{Environment.UserName}",
            Is64BitOperatingSystem = Environment.Is64BitOperatingSystem,
            Is64BitProcess = Environment.Is64BitProcess,
            OsArchitecture = RuntimeInformation.OSArchitecture.ToString(),
            OsVersion = Environment.OSVersion.VersionString
        };

        CollectComputerSystem(info);
        CollectOperatingSystem(info);
        CollectProcessor(info);
        CollectMemory(info);
        CollectMotherboardAndBios(info);
        CollectGpus(info);
        CollectDisks(info);
        CollectNetworkInterfaces(info);
        CollectMonitors(info);

        return info;
    }

    private static void CollectComputerSystem(PcSystemInfo info)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Domain, Workgroup, PartOfDomain FROM Win32_ComputerSystem");
            foreach (var obj in searcher.Get())
            {
                bool partOfDomain = SafeGet<bool>(obj, "PartOfDomain");
                info.DomainOrWorkgroup = partOfDomain
                    ? SafeGetString(obj, "Domain")
                    : SafeGetString(obj, "Workgroup");
                break;
            }
        }
        catch
        {
            info.DomainOrWorkgroup = Environment.UserDomainName;
        }
    }

    private static void CollectOperatingSystem(PcSystemInfo info)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Caption, Version, BuildNumber, OSArchitecture, LastBootUpTime, TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem");
            foreach (var obj in searcher.Get())
            {
                info.OsName = SafeGetString(obj, "Caption");
                info.OsVersion = SafeGetString(obj, "Version");
                info.OsBuildNumber = SafeGetString(obj, "BuildNumber");
                var arch = SafeGetString(obj, "OSArchitecture");
                if (!string.IsNullOrWhiteSpace(arch))
                {
                    info.OsArchitecture = arch;
                }

                var bootRaw = SafeGetString(obj, "LastBootUpTime");
                if (!string.IsNullOrWhiteSpace(bootRaw))
                {
                    var bootLocal = ManagementDateTimeConverter.ToDateTime(bootRaw);
                    var bootUtc = new DateTimeOffset(bootLocal.ToUniversalTime(), TimeSpan.Zero);
                    info.LastBootTimeUtc = bootUtc;
                    var uptime = DateTimeOffset.UtcNow - bootUtc;
                    info.UptimeFormatted = $"{(int)uptime.TotalDays}d {uptime.Hours:D2}h {uptime.Minutes:D2}m {uptime.Seconds:D2}s";
                }

                ulong totalKb = SafeGet<ulong>(obj, "TotalVisibleMemorySize");
                ulong freeKb = SafeGet<ulong>(obj, "FreePhysicalMemory");
                ulong totalBytes = totalKb * 1024;
                ulong freeBytes = freeKb * 1024;
                ulong usedBytes = totalBytes > freeBytes ? totalBytes - freeBytes : 0;

                info.Memory.TotalPhysicalBytes = totalBytes;
                info.Memory.AvailablePhysicalBytes = freeBytes;
                info.Memory.UsedPhysicalBytes = usedBytes;
                info.Memory.UsagePercentage = totalBytes > 0
                    ? Math.Round(usedBytes * 100.0 / totalBytes, 2)
                    : 0;
                break;
            }
        }
        catch
        {
            info.OsName = RuntimeInformation.OSDescription;
        }
    }

    private static void CollectProcessor(PcSystemInfo info)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, Manufacturer, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed FROM Win32_Processor");
            foreach (var obj in searcher.Get())
            {
                info.Processor = new ProcessorInfo
                {
                    Name = SafeGetString(obj, "Name"),
                    Manufacturer = SafeGetString(obj, "Manufacturer"),
                    PhysicalCores = Convert.ToInt32(SafeGet<uint>(obj, "NumberOfCores")),
                    LogicalProcessors = Convert.ToInt32(SafeGet<uint>(obj, "NumberOfLogicalProcessors")),
                    MaxClockSpeedMhz = SafeGet<uint>(obj, "MaxClockSpeed"),
                    Architecture = RuntimeInformation.ProcessArchitecture.ToString()
                };
                break;
            }
        }
        catch
        {
            info.Processor.LogicalProcessors = Environment.ProcessorCount;
        }
    }

    private static void CollectMemory(PcSystemInfo info)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT BankLabel, Manufacturer, Capacity, Speed FROM Win32_PhysicalMemory");
            foreach (var obj in searcher.Get())
            {
                info.Memory.Modules.Add(new MemoryModuleInfo
                {
                    BankLabel = SafeGetString(obj, "BankLabel"),
                    Manufacturer = SafeGetString(obj, "Manufacturer"),
                    CapacityBytes = SafeGet<ulong>(obj, "Capacity"),
                    SpeedMhz = SafeGet<uint>(obj, "Speed")
                });
            }
        }
        catch
        {
            // Ignorar si WMI no expone módulos individuales
        }
    }

    private static void CollectMotherboardAndBios(PcSystemInfo info)
    {
        try
        {
            using var boardSearcher = new ManagementObjectSearcher("SELECT Manufacturer, Product, SerialNumber FROM Win32_BaseBoard");
            foreach (var obj in boardSearcher.Get())
            {
                info.Motherboard.Manufacturer = SafeGetString(obj, "Manufacturer");
                info.Motherboard.Product = SafeGetString(obj, "Product");
                info.Motherboard.SerialNumber = SafeGetString(obj, "SerialNumber");
                break;
            }

            using var biosSearcher = new ManagementObjectSearcher("SELECT Manufacturer, SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS");
            foreach (var obj in biosSearcher.Get())
            {
                info.Motherboard.BiosVendor = SafeGetString(obj, "Manufacturer");
                info.Motherboard.BiosVersion = SafeGetString(obj, "SMBIOSBIOSVersion");
                info.Motherboard.BiosReleaseDate = SafeGetString(obj, "ReleaseDate");
                break;
            }
        }
        catch
        {
            // Ignorar si está restringido por permisos
        }
    }

    private static void CollectGpus(PcSystemInfo info)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, DriverVersion, AdapterRAM, CurrentHorizontalResolution, CurrentVerticalResolution FROM Win32_VideoController");
            foreach (var obj in searcher.Get())
            {
                uint hRes = SafeGet<uint>(obj, "CurrentHorizontalResolution");
                uint vRes = SafeGet<uint>(obj, "CurrentVerticalResolution");
                info.Gpus.Add(new GpuInfo
                {
                    Name = SafeGetString(obj, "Name"),
                    DriverVersion = SafeGetString(obj, "DriverVersion"),
                    AdapterRamBytes = SafeGet<uint>(obj, "AdapterRAM"),
                    CurrentResolution = (hRes > 0 && vRes > 0) ? $"{hRes}x{vRes}" : "N/A"
                });
            }
        }
        catch
        {
            // Ignorar si no hay GPUs WMI
        }
    }

    private static void CollectDisks(PcSystemInfo info)
    {
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady)
                {
                    continue;
                }

                long total = drive.TotalSize;
                long free = drive.AvailableFreeSpace;
                long used = total - free;
                info.Disks.Add(new DiskInfo
                {
                    Name = drive.Name,
                    VolumeLabel = drive.VolumeLabel,
                    DriveType = drive.DriveType.ToString(),
                    FileSystem = drive.DriveFormat,
                    TotalSizeBytes = total,
                    FreeSpaceBytes = free,
                    UsedSpaceBytes = used,
                    UsagePercentage = total > 0 ? Math.Round(used * 100.0 / total, 2) : 0
                });
            }
            catch
            {
                // Ignorar unidades inaccesibles
            }
        }
    }

    private static void CollectNetworkInterfaces(PcSystemInfo info)
    {
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            try
            {
                var ipProps = nic.GetIPProperties();
                var ipv4 = ipProps.UnicastAddresses
                    .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
                    .Select(a => a.Address.ToString())
                    .ToList();
                var ipv6 = ipProps.UnicastAddresses
                    .Where(a => a.Address.AddressFamily == AddressFamily.InterNetworkV6)
                    .Select(a => a.Address.ToString())
                    .ToList();

                var macBytes = nic.GetPhysicalAddress().GetAddressBytes();
                string mac = macBytes.Length > 0
                    ? string.Join(":", macBytes.Select(b => b.ToString("X2")))
                    : string.Empty;

                info.NetworkInterfaces.Add(new NetworkAdapterInfo
                {
                    Name = nic.Name,
                    Description = nic.Description,
                    InterfaceType = nic.NetworkInterfaceType.ToString(),
                    OperationalStatus = nic.OperationalStatus.ToString(),
                    MacAddress = mac,
                    IPv4Addresses = ipv4,
                    IPv6Addresses = ipv6,
                    SpeedMbps = nic.Speed > 0 ? nic.Speed / 1_000_000 : 0
                });
            }
            catch
            {
                // Ignorar adaptadores virtuales con error
            }
        }
    }

    private static void CollectMonitors(PcSystemInfo info)
    {
        foreach (var screen in Screen.AllScreens)
        {
            info.Monitors.Add(new MonitorInfo
            {
                DeviceName = screen.DeviceName,
                IsPrimary = screen.Primary,
                Width = screen.Bounds.Width,
                Height = screen.Bounds.Height,
                BitsPerPixel = screen.BitsPerPixel
            });
        }
    }

    private static string SafeGetString(ManagementBaseObject obj, string propertyName)
    {
        try
        {
            return obj[propertyName]?.ToString()?.Trim() ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static T SafeGet<T>(ManagementBaseObject obj, string propertyName) where T : struct
    {
        try
        {
            var value = obj[propertyName];
            if (value is null)
            {
                return default;
            }
            return (T)Convert.ChangeType(value, typeof(T));
        }
        catch
        {
            return default;
        }
    }
}

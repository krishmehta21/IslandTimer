using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using IslandDesk.Platform.Windows;

namespace IslandDesk.Widgets.System;

public sealed record SystemSnapshot(
    double CpuPercent,
    int LogicalCores,
    double MemoryPercent,
    double UsedMemoryGb,
    double TotalMemoryGb,
    string DriveName,
    double DriveUsedPercent,
    double DriveFreeGb,
    double DriveTotalGb,
    int BatteryPercent,
    bool BatteryCharging,
    bool HasBattery,
    TimeSpan? BatteryRemaining,
    TimeSpan Uptime,
    double DownloadBytesPerSec,
    double UploadBytesPerSec,
    int HealthScore,
    string HealthLabel);

public sealed class SystemMetricsProvider
{
    private readonly BatteryService _batteryService = new();
    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private bool _hasCpuBaseline;

    private long _prevBytesRecv;
    private long _prevBytesSent;
    private DateTimeOffset _prevNetSampleTime;
    private bool _hasNetBaseline;

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint LowDateTime;
        public uint HighDateTime;

        public ulong ToUInt64() => ((ulong)HighDateTime << 32) | LowDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FileTime idleTime, out FileTime kernelTime, out FileTime userTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    public SystemSnapshot Sample()
    {
        var cpuPercent = SampleCpuPercent();
        var (memPercent, usedMemGb, totalMemGb) = SampleMemory();
        var (driveName, driveUsedPercent, driveFreeGb, driveTotalGb) = SampleSystemDrive();
        var battery = _batteryService.GetStatus();
        var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
        var (downBps, upBps) = SampleNetwork();

        var (score, label) = ComputeHealth(cpuPercent, memPercent, driveUsedPercent, battery);

        return new SystemSnapshot(
            cpuPercent,
            Environment.ProcessorCount,
            memPercent,
            usedMemGb,
            totalMemGb,
            driveName,
            driveUsedPercent,
            driveFreeGb,
            driveTotalGb,
            battery.Percentage,
            battery.IsCharging,
            battery.HasBattery,
            battery.Remaining,
            uptime,
            downBps,
            upBps,
            score,
            label);
    }

    private double SampleCpuPercent()
    {
        if (!GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
        {
            return 0;
        }

        var idle = idleFt.ToUInt64();
        var kernel = kernelFt.ToUInt64();
        var user = userFt.ToUInt64();

        if (!_hasCpuBaseline)
        {
            _prevIdle = idle;
            _prevKernel = kernel;
            _prevUser = user;
            _hasCpuBaseline = true;
            return 0;
        }

        var idleDelta = idle - _prevIdle;
        var kernelDelta = kernel - _prevKernel;
        var userDelta = user - _prevUser;

        _prevIdle = idle;
        _prevKernel = kernel;
        _prevUser = user;

        var total = kernelDelta + userDelta;
        if (total == 0)
        {
            return 0;
        }

        var busy = total > idleDelta ? total - idleDelta : 0;
        return Math.Clamp(busy * 100.0 / total, 0, 100);
    }

    private static (double Percent, double UsedGb, double TotalGb) SampleMemory()
    {
        var mem = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref mem) || mem.TotalPhys == 0)
        {
            return (0, 0, 0);
        }

        const double gb = 1024.0 * 1024.0 * 1024.0;
        var totalGb = mem.TotalPhys / gb;
        var usedGb = (mem.TotalPhys - mem.AvailPhys) / gb;
        var pct = Math.Clamp((mem.TotalPhys - mem.AvailPhys) * 100.0 / mem.TotalPhys, 0, 100);
        return (pct, usedGb, totalGb);
    }

    private static (string Name, double UsedPercent, double FreeGb, double TotalGb) SampleSystemDrive()
    {
        try
        {
            var root = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            var drive = new DriveInfo(root);
            if (!drive.IsReady || drive.TotalSize == 0)
            {
                return (root.TrimEnd('\\'), 0, 0, 0);
            }

            const double gb = 1024.0 * 1024.0 * 1024.0;
            var totalGb = drive.TotalSize / gb;
            var freeGb = drive.AvailableFreeSpace / gb;
            var usedPct = Math.Clamp((drive.TotalSize - drive.AvailableFreeSpace) * 100.0 / drive.TotalSize, 0, 100);
            return (drive.Name.TrimEnd('\\'), usedPct, freeGb, totalGb);
        }
        catch
        {
            return ("C:", 0, 0, 0);
        }
    }

    private (double DownBps, double UpBps) SampleNetwork()
    {
        long totalRecv = 0;
        long totalSent = 0;

        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                var stats = nic.GetIPStatistics();
                totalRecv += stats.BytesReceived;
                totalSent += stats.BytesSent;
            }
        }
        catch
        {
            return (0, 0);
        }

        var now = DateTimeOffset.UtcNow;
        if (!_hasNetBaseline)
        {
            _prevBytesRecv = totalRecv;
            _prevBytesSent = totalSent;
            _prevNetSampleTime = now;
            _hasNetBaseline = true;
            return (0, 0);
        }

        var elapsed = (now - _prevNetSampleTime).TotalSeconds;
        var recvDelta = Math.Max(0, totalRecv - _prevBytesRecv);
        var sentDelta = Math.Max(0, totalSent - _prevBytesSent);

        _prevBytesRecv = totalRecv;
        _prevBytesSent = totalSent;
        _prevNetSampleTime = now;

        if (elapsed <= 0.05)
        {
            return (0, 0);
        }

        return (recvDelta / elapsed, sentDelta / elapsed);
    }

    private static (int Score, string Label) ComputeHealth(
        double cpuPercent,
        double memPercent,
        double driveUsedPercent,
        (int Percentage, bool IsCharging, bool IsBatterySaver, TimeSpan? Remaining, bool HasBattery) battery)
    {
        var score = 100;

        if (cpuPercent > 90) score -= 18;
        else if (cpuPercent > 75) score -= 8;

        if (memPercent > 90) score -= 20;
        else if (memPercent > 80) score -= 10;

        if (driveUsedPercent > 95) score -= 20;
        else if (driveUsedPercent > 88) score -= 10;

        if (battery.HasBattery && !battery.IsCharging && battery.Percentage < 15)
        {
            score -= 12;
        }

        score = Math.Clamp(score, 0, 100);
        var label = score >= 85 ? "Healthy" : score >= 65 ? "Moderate" : "Attention";
        return (score, label);
    }

    public static string FormatRate(double bytesPerSec)
    {
        if (bytesPerSec >= 1024 * 1024)
        {
            return $"{bytesPerSec / (1024 * 1024):0.0} MB/s";
        }

        return $"{bytesPerSec / 1024:0} KB/s";
    }

    public static string FormatUptime(TimeSpan uptime)
    {
        if (uptime.TotalDays >= 1)
        {
            return $"{(int)uptime.TotalDays}d {uptime.Hours}h {uptime.Minutes}m";
        }

        return $"{uptime.Hours}h {uptime.Minutes}m";
    }
}

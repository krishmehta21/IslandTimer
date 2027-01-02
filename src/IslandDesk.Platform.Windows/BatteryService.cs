using System.Runtime.InteropServices;

namespace IslandDesk.Platform.Windows;

public sealed class BatteryService
{
    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out SystemPowerStatus lpSystemPowerStatus);

    public (int Percentage, bool IsCharging, bool IsBatterySaver, TimeSpan? Remaining, bool HasBattery) GetStatus()
    {
        if (!GetSystemPowerStatus(out var status))
        {
            return (100, true, false, null, false);
        }

        var hasBattery = (status.BatteryFlag & 128) == 0 && status.BatteryLifePercent <= 100;
        var pct = hasBattery ? (int)status.BatteryLifePercent : 100;
        var charging = status.ACLineStatus == 1;
        var saver = (status.SystemStatusFlag & 1) != 0;
        TimeSpan? remaining = status.BatteryLifeTime > 0 ? TimeSpan.FromSeconds(status.BatteryLifeTime) : null;
        return (pct, charging, saver, remaining, hasBattery);
    }
}

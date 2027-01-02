using System.Diagnostics;
using System.Runtime.InteropServices;

namespace IslandDesk.Platform.Windows;

/// <summary>
/// Applies Windows Efficiency Mode (EcoQoS), BelowNormal priority, and working-set trimming
/// to keep background Island-only footprint as low as possible.
/// </summary>
public static class ProcessOptimizer
{
    private const int ProcessPowerThrottling = 4;
    private const uint ProcessPowerThrottlingCurrentVersion = 1;
    private const uint ProcessPowerThrottlingExecutionSpeed = 0x1;

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessPowerThrottlingState
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessInformation(
        IntPtr hProcess,
        int processInformationClass,
        ref ProcessPowerThrottlingState processInformation,
        int processInformationSize);

    [DllImport("psapi.dll", SetLastError = true)]
    private static extern bool EmptyWorkingSet(IntPtr hProcess);

    public static void ApplyIdleEfficiencyProfile()
    {
        try
        {
            using var proc = Process.GetCurrentProcess();
            proc.PriorityClass = ProcessPriorityClass.BelowNormal;

            var state = new ProcessPowerThrottlingState
            {
                Version = ProcessPowerThrottlingCurrentVersion,
                ControlMask = ProcessPowerThrottlingExecutionSpeed,
                StateMask = ProcessPowerThrottlingExecutionSpeed
            };
            _ = SetProcessInformation(
                proc.Handle,
                ProcessPowerThrottling,
                ref state,
                Marshal.SizeOf<ProcessPowerThrottlingState>());
        }
        catch
        {
            // Non-fatal on older Windows builds or restricted environments.
        }
    }

    public static void TrimWorkingSet()
    {
        try
        {
            GC.Collect(2, GCCollectionMode.Optimized, blocking: false, compacting: true);
            using var proc = Process.GetCurrentProcess();
            _ = EmptyWorkingSet(proc.Handle);
        }
        catch
        {
            // Ignore trimming failures.
        }
    }
}

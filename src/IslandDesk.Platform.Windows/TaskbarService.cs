using System.Diagnostics;
using System.Runtime.InteropServices;

namespace IslandDesk.Platform.Windows;

public sealed class TaskbarService : IDisposable
{
    private const int SwHide = 0;
    private const int SwShow = 5;

    private readonly string _cleanExitEventName = $"Local\\IslandDeskCleanExit_{Environment.ProcessId}";
    private EventWaitHandle? _cleanExitEvent;
    private Process? _watchdogProcess;
    private bool _isHidden;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string lpClassName, string? lpWindowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string? lpszWindow);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    public void SetTaskbarVisible(bool visible)
    {
        if (!visible)
        {
            EnsureWatchdogStarted();
        }

        var cmd = visible ? SwShow : SwHide;
        var primary = FindWindow("Shell_TrayWnd", null);
        if (primary != IntPtr.Zero)
        {
            ShowWindow(primary, cmd);
        }

        var secondary = IntPtr.Zero;
        while ((secondary = FindWindowEx(IntPtr.Zero, secondary, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
        {
            ShowWindow(secondary, cmd);
        }

        _isHidden = !visible;
    }

    private void EnsureWatchdogStarted()
    {
        if (_watchdogProcess is { HasExited: false })
        {
            return;
        }

        _cleanExitEvent ??= new EventWaitHandle(false, EventResetMode.ManualReset, _cleanExitEventName);
        _cleanExitEvent.Reset();

        var watchdogPath = Path.Combine(AppContext.BaseDirectory, "IslandDesk.Watchdog.exe");
        if (!File.Exists(watchdogPath))
        {
            return;
        }

        try
        {
            _watchdogProcess = Process.Start(new ProcessStartInfo
            {
                FileName = watchdogPath,
                Arguments = $"{Environment.ProcessId} \"{_cleanExitEventName}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }
        catch
        {
            // Non-fatal if watchdog cannot launch.
        }
    }

    public void Dispose()
    {
        if (_isHidden)
        {
            SetTaskbarVisible(true);
        }

        try
        {
            _cleanExitEvent?.Set();
            _cleanExitEvent?.Dispose();
        }
        catch
        {
            // Ignore cleanup errors.
        }
    }
}

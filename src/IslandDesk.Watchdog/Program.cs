using System.Diagnostics;
using System.Runtime.InteropServices;

namespace IslandDesk.Watchdog;

internal static class Program
{
    private const int SwShow = 5;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string lpClassName, string? lpWindowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string? lpszWindow);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    private static void Main(string[] args)
    {
        if (args.Length < 2 || !int.TryParse(args[0], out var parentPid))
        {
            return;
        }

        var cleanExitEventName = args[1];

        try
        {
            using var parent = Process.GetProcessById(parentPid);
            parent.WaitForExit();
        }
        catch
        {
            // Parent already exited.
        }

        var cleanExit = false;
        try
        {
            if (EventWaitHandle.TryOpenExisting(cleanExitEventName, out var evt))
            {
                using (evt)
                {
                    cleanExit = evt.WaitOne(0);
                }
            }
        }
        catch
        {
            cleanExit = false;
        }

        if (!cleanExit)
        {
            RestoreAllTaskbars();
        }
    }

    private static void RestoreAllTaskbars()
    {
        var primary = FindWindow("Shell_TrayWnd", null);
        if (primary != IntPtr.Zero)
        {
            ShowWindow(primary, SwShow);
        }

        var secondary = IntPtr.Zero;
        while ((secondary = FindWindowEx(IntPtr.Zero, secondary, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
        {
            ShowWindow(secondary, SwShow);
        }
    }
}

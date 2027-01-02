using System.Runtime.InteropServices;
using System.Text;

namespace IslandDesk.Platform.Windows;

public sealed record MonitorBounds(string DeviceName, int Left, int Top, int Width, int Height, int Dpi);

public sealed class WindowInteropService
{
    private const int GwlHwndParent = -8;
    private const int GwlExStyle = -20;
    private const int GwlpHwndParent = -8;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExTransparent = 0x00000020;
    private const int WsExNoActivate = 0x08000000;
    private const int WsExLayered = 0x00080000;
    private const uint LwaAlpha = 0x00000002;
    private static readonly IntPtr HwndTopMost = new(-1);
    private static readonly IntPtr HwndNoTopMost = new(-2);
    private static readonly IntPtr HwndBottom = new(1);
    private const uint EventSystemForeground = 0x0003;
    private const uint WinEventOutOfContext = 0x0000;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpShowWindow = 0x0040;
    private const int SwShowNoActivate = 4;
    private const uint WdaNone = 0x00000000;
    private const uint WdaExcludeFromCapture = 0x00000011;

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public int cbSize;
        public Rect rcMonitor;
        public Rect rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }

    private enum QueryUserNotificationState
    {
        NotPresent = 1,
        Busy = 2,
        RunningD3DFullScreen = 3,
        PresentationMode = 4,
        AcceptsNotifications = 5,
        QuietTime = 6,
        App = 7
    }

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref Rect lprcMonitor, IntPtr dwData);
    private delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
    private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string lpClassName, string? lpWindowName);

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string? lpszWindow);

    [DllImport("user32.dll")]
    private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, UIntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out UIntPtr lpdwResult);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out Rect lpRect);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfoEx lpmi);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out QueryUserNotificationState pquns);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc, WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(IntPtr hWinEventHook);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    public void AttachToDesktopWorkerW(IntPtr hwnd, int widthPx, int heightPx)
    {
        // Avoid SetParent on WinUI 3 HWNDs (causes CoreMessagingXP 0xc000027b on Win11 24H2).
        // Use WS_EX_LAYERED | WS_EX_TRANSPARENT + GWLP_HWNDPARENT=Progman so the wallpaper
        // is visually opaque, survives Win+D, and passes all clicks/right-clicks to Desktop!
        var exStyle = GetWindowLong(hwnd, GwlExStyle);
        exStyle |= WsExToolWindow | WsExNoActivate | WsExTransparent | WsExLayered;
        SetWindowLong(hwnd, GwlExStyle, exStyle);
        _ = SetLayeredWindowAttributes(hwnd, 0, 255, LwaAlpha);

        var progman = FindWindow("Progman", null);
        if (progman != IntPtr.Zero)
        {
            SetWindowLongPtr(hwnd, GwlHwndParent, progman);
        }

        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, widthPx, heightPx, SwpNoActivate | SwpShowWindow);
    }

    public void PlaceBelowWindow(IntPtr hwnd, IntPtr referenceHwnd)
    {
        if (IsIconic(hwnd))
        {
            ShowWindow(hwnd, SwShowNoActivate);
        }

        var insertAfter = referenceHwnd != IntPtr.Zero && referenceHwnd != hwnd ? referenceHwnd : IntPtr.Zero;
        SetWindowPos(
            hwnd,
            insertAfter,
            0, 0, 0, 0,
            SwpNoMove | SwpNoSize | SwpNoActivate | SwpShowWindow);
    }

    public void AttachToProgman(IntPtr hwnd)
    {
        var progman = FindWindow("Progman", null);
        if (progman != IntPtr.Zero && IntPtr.Size == 8)
        {
            _ = SetWindowLongPtr64(hwnd, GwlpHwndParent, progman);
        }
    }

    public void ConfigureOverlayWindow(IntPtr hwnd, bool alwaysOnTop, bool toolWindow, bool noActivate, bool excludeFromCapture)
    {
        var exStyle = GetWindowLong(hwnd, GwlExStyle);
        if (toolWindow) exStyle |= WsExToolWindow;
        if (noActivate) exStyle |= WsExNoActivate;
        SetWindowLong(hwnd, GwlExStyle, exStyle);

        if (!alwaysOnTop)
        {
            var progman = FindWindow("Progman", null);
            if (progman != IntPtr.Zero)
            {
                SetWindowLongPtr(hwnd, GwlHwndParent, progman);
            }
        }
        else
        {
            SetWindowLongPtr(hwnd, GwlHwndParent, IntPtr.Zero);
        }

        SetWindowPos(
            hwnd,
            alwaysOnTop ? HwndTopMost : HwndNoTopMost,
            0, 0, 0, 0,
            SwpNoMove | SwpNoSize | SwpNoActivate);

        SetWindowDisplayAffinity(hwnd, excludeFromCapture ? WdaExcludeFromCapture : WdaNone);
    }

    public void SetAlwaysOnTop(IntPtr hwnd, bool alwaysOnTop)
    {
        if (!alwaysOnTop)
        {
            var progman = FindWindow("Progman", null);
            if (progman != IntPtr.Zero)
            {
                SetWindowLongPtr(hwnd, GwlHwndParent, progman);
            }
        }
        else
        {
            SetWindowLongPtr(hwnd, GwlHwndParent, IntPtr.Zero);
        }

        SetWindowPos(
            hwnd,
            alwaysOnTop ? HwndTopMost : HwndNoTopMost,
            0, 0, 0, 0,
            SwpNoMove | SwpNoSize | SwpNoActivate);
    }

    public void BringAboveDesktop(IntPtr hwnd)
    {
        if (IsIconic(hwnd))
        {
            ShowWindow(hwnd, SwShowNoActivate);
        }

        SetWindowPos(
            hwnd,
            IntPtr.Zero, // HWND_TOP
            0, 0, 0, 0,
            SwpNoMove | SwpNoSize | SwpNoActivate | SwpShowWindow);
    }

    public void SendToDesktopBottom(IntPtr hwnd)
    {
        // Place immediately behind the foreground app window rather than HWND_BOTTOM
        // so the overlay stays below active apps but never sinks behind Progman/wallpaper.
        var fg = GetForegroundWindow();
        var insertAfter = fg != IntPtr.Zero && fg != hwnd ? fg : HwndBottom;
        SetWindowPos(
            hwnd,
            insertAfter,
            0, 0, 0, 0,
            SwpNoMove | SwpNoSize | SwpNoActivate);
    }

    public bool IsDesktopOrOwnWindowForeground(IReadOnlySet<IntPtr> ownWindows)
    {
        var fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || ownWindows.Contains(fg))
        {
            return true;
        }

        var sb = new StringBuilder(64);
        _ = GetClassName(fg, sb, sb.Capacity);
        return sb.ToString() is "Progman" or "WorkerW";
    }

    public IDisposable SubscribeForegroundChanged(Action<IntPtr> onForegroundChanged)
    {
        WinEventDelegate proc = (_, _, hwnd, _, _, _, _) => onForegroundChanged(hwnd);
        var hook = SetWinEventHook(
            EventSystemForeground,
            EventSystemForeground,
            IntPtr.Zero,
            proc,
            0,
            0,
            WinEventOutOfContext);

        return new WinEventSubscription(hook, proc);
    }

    private sealed class WinEventSubscription(IntPtr hook, WinEventDelegate proc) : IDisposable
    {
        private IntPtr _hook = hook;
        private WinEventDelegate? _proc = proc;

        public void Dispose()
        {
            if (_hook != IntPtr.Zero)
            {
                _ = UnhookWinEvent(_hook);
                _hook = IntPtr.Zero;
            }
            _proc = null;
        }
    }

    public IReadOnlyList<MonitorBounds> GetAllMonitors()
    {
        var list = new List<MonitorBounds>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr _, ref Rect _, IntPtr _) =>
        {
            var mi = new MonitorInfoEx { cbSize = Marshal.SizeOf<MonitorInfoEx>() };
            if (GetMonitorInfo(hMon, ref mi))
            {
                uint dpiX = 96;
                try { _ = GetDpiForMonitor(hMon, 0, out dpiX, out _); } catch { }
                list.Add(new MonitorBounds(
                    mi.szDevice,
                    mi.rcMonitor.Left,
                    mi.rcMonitor.Top,
                    mi.rcMonitor.Right - mi.rcMonitor.Left,
                    mi.rcMonitor.Bottom - mi.rcMonitor.Top,
                    (int)dpiX));
            }
            return true;
        }, IntPtr.Zero);
        return list;
    }

    public bool IsFullscreenAppActive(IReadOnlySet<IntPtr> ownWindows)
    {
        if (SHQueryUserNotificationState(out var state) == 0 &&
            state is QueryUserNotificationState.RunningD3DFullScreen or QueryUserNotificationState.PresentationMode)
        {
            return true;
        }

        var fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || ownWindows.Contains(fg))
        {
            return false;
        }

        var sb = new StringBuilder(64);
        _ = GetClassName(fg, sb, sb.Capacity);
        var cls = sb.ToString();
        if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
        {
            return false;
        }

        if (!GetWindowRect(fg, out var rect))
        {
            return false;
        }

        var mon = MonitorFromWindow(fg, 2);
        var mi = new MonitorInfoEx { cbSize = Marshal.SizeOf<MonitorInfoEx>() };
        if (!GetMonitorInfo(mon, ref mi))
        {
            return false;
        }

        return rect.Left <= mi.rcMonitor.Left &&
               rect.Top <= mi.rcMonitor.Top &&
               rect.Right >= mi.rcMonitor.Right &&
               rect.Bottom >= mi.rcMonitor.Bottom;
    }
}

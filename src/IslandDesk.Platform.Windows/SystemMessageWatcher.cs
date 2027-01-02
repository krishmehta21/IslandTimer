using System.Runtime.InteropServices;

namespace IslandDesk.Platform.Windows;

/// <summary>
/// Lightweight Win32 message-only window watcher for display changes, sleep/wake,
/// session lock/unlock, and Explorer restarts (TaskbarCreated).
/// Runs on its own thread with zero polling.
/// </summary>
public sealed class SystemMessageWatcher : IDisposable
{
    private const uint WmClose = 0x0010;
    private const uint WmDestroy = 0x0002;
    private const uint WmDisplayChange = 0x007E;
    private const uint WmPowerBroadcast = 0x0218;
    private const uint WmWtsSessionChange = 0x02B1;
    private const uint WmDpiChanged = 0x02E0;

    private const int PbtApmSuspend = 0x0004;
    private const int PbtApmResumeSuspend = 0x0007;
    private const int PbtApmResumeAutomatic = 0x0012;

    private const int WtsSessionLock = 0x0007;
    private const int WtsSessionUnlock = 0x0008;
    private const uint NotifyForThisSession = 0;

    private delegate IntPtr WndProcDelegate(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WndClassEx
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int ptX;
        public int ptY;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassEx(ref WndClassEx lpwcx);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(
        uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
        int x, int y, int nWidth, int nHeight,
        IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern void PostQuitMessage(int nExitCode);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out Msg lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref Msg lpMsg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref Msg lpMsg);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string lpString);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool UnregisterClass(string lpClassName, IntPtr hInstance);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("wtsapi32.dll")]
    private static extern bool WTSRegisterSessionNotification(IntPtr hWnd, uint dwFlags);

    [DllImport("wtsapi32.dll")]
    private static extern bool WTSUnRegisterSessionNotification(IntPtr hWnd);

    private readonly string _className = $"TesseraSysMsg_{Environment.ProcessId}_{Guid.NewGuid():N}";
    private readonly uint _taskbarCreatedMsg;
    private readonly WndProcDelegate _wndProc;
    private Thread? _thread;
    private IntPtr _hwnd;
    private bool _disposed;

    public event Action? DisplayChanged;
    public event Action<bool>? PowerSuspendedChanged;
    public event Action<bool>? SessionLockedChanged;
    public event Action? TaskbarCreated;

    public SystemMessageWatcher()
    {
        _taskbarCreatedMsg = RegisterWindowMessage("TaskbarCreated");
        _wndProc = WndProc;
    }

    public void Start()
    {
        if (_thread is not null || _disposed) return;

        var ready = new ManualResetEventSlim(false);
        _thread = new Thread(() => RunMessageLoop(ready))
        {
            IsBackground = true,
            Name = "Tessera.SystemMessageWatcher"
        };
        _thread.Start();
        ready.Wait(TimeSpan.FromSeconds(2));
    }

    private void RunMessageLoop(ManualResetEventSlim ready)
    {
        var hInst = GetModuleHandle(null);
        var wc = new WndClassEx
        {
            cbSize = (uint)Marshal.SizeOf<WndClassEx>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = hInst,
            lpszClassName = _className
        };

        RegisterClassEx(ref wc);

        // Top-level invisible tool window so Explorer broadcasts (TaskbarCreated,
        // WM_DISPLAYCHANGE, WM_POWERBROADCAST) are reliably delivered.
        _hwnd = CreateWindowEx(
            0x00000080, // WS_EX_TOOLWINDOW
            _className,
            "TesseraSysMsg",
            0,
            0, 0, 0, 0,
            IntPtr.Zero,
            IntPtr.Zero,
            hInst,
            IntPtr.Zero);

        if (_hwnd != IntPtr.Zero)
        {
            try { _ = WTSRegisterSessionNotification(_hwnd, NotifyForThisSession); } catch { }
        }

        ready.Set();

        if (_hwnd == IntPtr.Zero) return;

        while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }

        try { _ = WTSUnRegisterSessionNotification(_hwnd); } catch { }
        _hwnd = IntPtr.Zero;
        UnregisterClass(_className, hInst);
    }

    private IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (msg == _taskbarCreatedMsg && _taskbarCreatedMsg != 0)
            {
                TaskbarCreated?.Invoke();
                return IntPtr.Zero;
            }

            switch (msg)
            {
                case WmDisplayChange:
                case WmDpiChanged:
                    DisplayChanged?.Invoke();
                    return IntPtr.Zero;

                case WmPowerBroadcast:
                    var evt = wParam.ToInt32();
                    if (evt == PbtApmSuspend)
                        PowerSuspendedChanged?.Invoke(true);
                    else if (evt is PbtApmResumeSuspend or PbtApmResumeAutomatic)
                        PowerSuspendedChanged?.Invoke(false);
                    return IntPtr.Zero;

                case WmWtsSessionChange:
                    var sess = wParam.ToInt32();
                    if (sess == WtsSessionLock)
                        SessionLockedChanged?.Invoke(true);
                    else if (sess == WtsSessionUnlock)
                        SessionLockedChanged?.Invoke(false);
                    return IntPtr.Zero;

                case WmClose:
                    DestroyWindow(hwnd);
                    return IntPtr.Zero;

                case WmDestroy:
                    PostQuitMessage(0);
                    return IntPtr.Zero;
            }
        }
        catch
        {
            // Never throw across native WndProc boundary.
        }

        return DefWindowProc(hwnd, msg, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_hwnd != IntPtr.Zero)
        {
            PostMessage(_hwnd, WmClose, IntPtr.Zero, IntPtr.Zero);
        }

        _thread?.Join(TimeSpan.FromSeconds(1));
        _thread = null;
    }
}

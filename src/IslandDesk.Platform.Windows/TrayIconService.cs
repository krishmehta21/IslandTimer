using System.Runtime.InteropServices;

namespace IslandDesk.Platform.Windows;

public sealed class TrayIconService : IDisposable
{
    private const int WmUser = 0x0400;
    private const int WmTrayCallback = WmUser + 1;
    private const int WmCommand = 0x0111;
    private const int WmDestroy = 0x0002;
    private const int WmRButtonUp = 0x0205;
    private const int WmLButtonDblClk = 0x0203;
    private const int WmQuit = 0x0012;

    private const uint NimAdd = 0x00000000;
    private const uint NimDelete = 0x00000002;
    private const uint NifMessage = 0x00000001;
    private const uint NifIcon = 0x00000002;
    private const uint NifTip = 0x00000004;

    private const uint MfString = 0x00000000;
    private const uint MfSeparator = 0x00000800;
    private const uint TpmRightAlign = 0x0008;
    private const uint TpmBottomAlign = 0x0020;

    private const int CmdOpenHub = 1001;
    private const int CmdToggleIsland = 1002;
    private const int CmdSettings = 1003;
    private const int CmdQuit = 1004;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public int cbSize;
        public IntPtr hWnd;
        public int uID;
        public uint uFlags;
        public int uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WndClassEx
    {
        public uint cbSize;
        public uint style;
        public WndProc lpfnWndProc;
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
    private struct PointNative { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public PointNative pt;
    }

    private delegate IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(uint dwMessage, ref NotifyIconData lpData);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassEx(ref WndClassEx lpwcx);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(
        int dwExStyle, string lpClassName, string lpWindowName, int dwStyle,
        int x, int y, int nWidth, int nHeight, IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out Msg lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref Msg lpMsg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref Msg lpMsg);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenu(IntPtr hMenu, uint uFlags, UIntPtr uIDNewItem, string? lpNewItem);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll")]
    private static extern bool TrackPopupMenu(IntPtr hMenu, uint uFlags, int x, int y, int nReserved, IntPtr hWnd, IntPtr prcRect);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out PointNative lpPoint);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadImage(IntPtr hInst, string lpszName, uint uType, int cxDesired, int cyDesired, uint fuLoad);

    [DllImport("user32.dll")]
    private static extern IntPtr LoadIcon(IntPtr hInstance, IntPtr lpIconName);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    private Action? _onOpenHub;
    private Action? _onToggleIsland;
    private Action? _onOpenSettings;
    private Action? _onQuit;

    private Thread? _thread;
    private IntPtr _hwnd;
    private IntPtr _hIcon;
    private bool _ownsIcon;
    private WndProc? _wndProcDelegate;
    private bool _disposed;

    public void Start(Action onOpenHub, Action onToggleIsland, Action onSettings, Action onQuit, string? iconPath = null)
    {
        if (_thread is not null) return;
        _onOpenHub = onOpenHub;
        _onToggleIsland = onToggleIsland;
        _onOpenSettings = onSettings;
        _onQuit = onQuit;
        var resolvedIcon = iconPath ?? Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");

        _thread = new Thread(() => RunMessageLoop(resolvedIcon))
        {
            IsBackground = true,
            Name = "Tessera.TrayIcon"
        };
        _thread.Start();
    }

    private void RunMessageLoop(string iconPath)
    {
        var hInst = GetModuleHandle(null);
        var clsName = $"TesseraTray_{Environment.ProcessId}";
        _wndProcDelegate = WindowProc;

        var wc = new WndClassEx
        {
            cbSize = (uint)Marshal.SizeOf<WndClassEx>(),
            lpfnWndProc = _wndProcDelegate,
            hInstance = hInst,
            lpszClassName = clsName
        };
        RegisterClassEx(ref wc);

        _hwnd = CreateWindowEx(0, clsName, "TesseraTray", 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);
        if (_hwnd == IntPtr.Zero) return;

        if (File.Exists(iconPath))
        {
            _hIcon = LoadImage(IntPtr.Zero, iconPath, 1 /* IMAGE_ICON */, 32, 32, 0x0010 /* LR_LOADFROMFILE */);
            _ownsIcon = _hIcon != IntPtr.Zero;
        }
        if (_hIcon == IntPtr.Zero)
        {
            _hIcon = LoadIcon(IntPtr.Zero, new IntPtr(32512)); // IDI_APPLICATION
        }

        var nid = new NotifyIconData
        {
            cbSize = Marshal.SizeOf<NotifyIconData>(),
            hWnd = _hwnd,
            uID = 1,
            uFlags = NifMessage | NifIcon | NifTip,
            uCallbackMessage = WmTrayCallback,
            hIcon = _hIcon,
            szTip = "Tessera"
        };
        Shell_NotifyIcon(NimAdd, ref nid);

        while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }

        Shell_NotifyIcon(NimDelete, ref nid);
        if (_ownsIcon && _hIcon != IntPtr.Zero)
        {
            DestroyIcon(_hIcon);
            _hIcon = IntPtr.Zero;
        }
    }

    private IntPtr WindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WmTrayCallback)
        {
            var evt = lParam.ToInt32() & 0xFFFF;
            if (evt == WmRButtonUp)
            {
                ShowContextMenu(hWnd);
                return IntPtr.Zero;
            }
            if (evt == WmLButtonDblClk)
            {
                _onOpenHub?.Invoke();
                return IntPtr.Zero;
            }
        }
        else if (msg == WmCommand)
        {
            var cmd = wParam.ToInt32() & 0xFFFF;
            switch (cmd)
            {
                case CmdOpenHub: _onOpenHub?.Invoke(); break;
                case CmdToggleIsland: _onToggleIsland?.Invoke(); break;
                case CmdSettings: _onOpenSettings?.Invoke(); break;
                case CmdQuit: _onQuit?.Invoke(); break;
            }
            return IntPtr.Zero;
        }
        else if (msg == WmDestroy)
        {
            PostMessage(hWnd, WmQuit, IntPtr.Zero, IntPtr.Zero);
            return IntPtr.Zero;
        }

        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private static void ShowContextMenu(IntPtr hWnd)
    {
        var menu = CreatePopupMenu();
        if (menu == IntPtr.Zero) return;
        try
        {
            AppendMenu(menu, MfString, (UIntPtr)CmdOpenHub, "Open Hub (Ctrl+Alt+W)");
            AppendMenu(menu, MfString, (UIntPtr)CmdToggleIsland, "Toggle Island (Ctrl+Alt+H)");
            AppendMenu(menu, MfString, (UIntPtr)CmdSettings, "Settings");
            AppendMenu(menu, MfSeparator, UIntPtr.Zero, null);
            AppendMenu(menu, MfString, (UIntPtr)CmdQuit, "Quit Tessera");

            SetForegroundWindow(hWnd);
            GetCursorPos(out var pt);
            TrackPopupMenu(menu, TpmRightAlign | TpmBottomAlign, pt.X, pt.Y, 0, hWnd, IntPtr.Zero);
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_hwnd != IntPtr.Zero)
        {
            var nid = new NotifyIconData
            {
                cbSize = Marshal.SizeOf<NotifyIconData>(),
                hWnd = _hwnd,
                uID = 1
            };
            Shell_NotifyIcon(NimDelete, ref nid);
            PostMessage(_hwnd, WmDestroy, IntPtr.Zero, IntPtr.Zero);
            _hwnd = IntPtr.Zero;
        }
    }
}

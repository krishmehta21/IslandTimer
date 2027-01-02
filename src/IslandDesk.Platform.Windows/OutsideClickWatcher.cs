using System.Runtime.InteropServices;

namespace IslandDesk.Platform.Windows;

/// <summary>
/// Lightweight low-level mouse hook (WH_MOUSE_LL) that detects clicks outside
/// a given screen-space region with zero polling. Attached ONLY while a transient
/// surface (Hub or QuickCard) is open, and detached immediately on close.
/// </summary>
public sealed class OutsideClickWatcher : IDisposable
{
    private const int WhMouseLl = 14;
    private const int WmLButtonDown = 0x0201;
    private const int WmRButtonDown = 0x0204;
    private const int WmMButtonDown = 0x0207;

    private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct PointNative
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MsllHookStruct
    {
        public PointNative Pt;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public IntPtr DwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    private readonly LowLevelMouseProc _hookProc;
    private IntPtr _hookHandle;
    private Func<int, int, bool>? _isPointInside;
    private bool _disposed;

    public readonly record struct ScreenRect(int Left, int Top, int Right, int Bottom)
    {
        public bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;
    }

    /// <summary>
    /// Raised on the hook thread when a left, right, or middle button down occurs
    /// outside the active bounds. Subscribers should marshal UI actions via DispatcherQueue.
    /// </summary>
    public event Action? OutsideClicked;

    public bool IsActive => _hookHandle != IntPtr.Zero;

    public OutsideClickWatcher()
    {
        _hookProc = HookCallback;
    }

    public void Start(Func<ScreenRect> getBounds)
    {
        Start((x, y) => getBounds().Contains(x, y));
    }

    public void Start(Func<int, int, bool> isPointInside)
    {
        if (_disposed) return;

        _isPointInside = isPointInside;
        if (_hookHandle != IntPtr.Zero) return;

        var hMod = GetModuleHandle(null);
        _hookHandle = SetWindowsHookEx(WhMouseLl, _hookProc, hMod, 0);
    }

    public void Stop()
    {
        _isPointInside = null;
        if (_hookHandle == IntPtr.Zero) return;

        try
        {
            _ = UnhookWindowsHookEx(_hookHandle);
        }
        finally
        {
            _hookHandle = IntPtr.Zero;
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (nCode >= 0 && lParam != IntPtr.Zero)
            {
                var msg = wParam.ToInt32();
                if (msg is WmLButtonDown or WmRButtonDown or WmMButtonDown)
                {
                    var hookStruct = Marshal.PtrToStructure<MsllHookStruct>(lParam);
                    var predicate = _isPointInside;
                    if (predicate is not null && !predicate(hookStruct.Pt.X, hookStruct.Pt.Y))
                    {
                        OutsideClicked?.Invoke();
                    }
                }
            }
        }
        catch
        {
            // Never throw across native hook boundary.
        }

        return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }
}

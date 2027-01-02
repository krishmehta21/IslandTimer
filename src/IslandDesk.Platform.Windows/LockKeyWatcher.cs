using System.Runtime.InteropServices;

namespace IslandDesk.Platform.Windows;

/// <summary>
/// Opt-in, zero-polling low-level keyboard hook (WH_KEYBOARD_LL) watcher for
/// Caps Lock, Num Lock, and Scroll Lock toggle state flips. Off until enabled;
/// installs its hook on a dedicated lightweight message loop thread only while active.
/// </summary>
public sealed class LockKeyWatcher : IDisposable
{
    public const int VkCapital = 0x14;
    public const int VkNumLock = 0x90;
    public const int VkScroll = 0x91;

    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;
    private const uint WmQuit = 0x0012;
    private const uint WmCheckLockKey = 0x0402;

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KbdLlHookStruct
    {
        public uint VkCode;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr DwExtraInfo;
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

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int nVirtKey);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out Msg lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    private static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    private readonly object _sync = new();
    private readonly LowLevelKeyboardProc _hookProc;
    private Thread? _thread;
    private uint _threadId;
    private IntPtr _hookHandle;
    private bool _lastCaps;
    private bool _lastNum;
    private bool _lastScroll;
    private bool _disposed;

    /// <summary>
    /// Raised when Caps Lock, Num Lock, or Scroll Lock toggles state.
    /// Arguments are (keyName, isOn). Subscribers should marshal UI updates to DispatcherQueue.
    /// </summary>
    public event Action<string, bool>? LockKeyChanged;

    public bool IsEnabled
    {
        get
        {
            lock (_sync)
            {
                return _thread is not null;
            }
        }
    }

    public LockKeyWatcher()
    {
        _hookProc = HookCallback;
    }

    public static bool IsKeyOn(int virtualKey)
    {
        return (GetKeyState(virtualKey) & 0x0001) != 0;
    }

    public void SetEnabled(bool enabled)
    {
        if (enabled)
        {
            Start();
        }
        else
        {
            Stop();
        }
    }

    public void Start()
    {
        ManualResetEventSlim? ready = null;
        lock (_sync)
        {
            if (_disposed || _thread is not null) return;

            ready = new ManualResetEventSlim(false);
            _thread = new Thread(() => MessageLoop(ready))
            {
                IsBackground = true,
                Name = "IslandDesk.LockKeys"
            };
            _thread.Start();
        }

        ready.Wait(TimeSpan.FromSeconds(2));
        ready.Dispose();
    }

    public void Stop()
    {
        Thread? threadToJoin;
        uint threadId;
        lock (_sync)
        {
            threadToJoin = _thread;
            threadId = _threadId;
            _thread = null;
            _threadId = 0;
        }

        if (threadId != 0)
        {
            PostThreadMessage(threadId, WmQuit, IntPtr.Zero, IntPtr.Zero);
        }

        threadToJoin?.Join(TimeSpan.FromSeconds(1));
    }

    private void MessageLoop(ManualResetEventSlim ready)
    {
        try
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }
                _threadId = GetCurrentThreadId();
            }

            // Seed baseline states so startup never emits phantom flip events.
            _lastCaps = IsKeyOn(VkCapital);
            _lastNum = IsKeyOn(VkNumLock);
            _lastScroll = IsKeyOn(VkScroll);

            var hMod = GetModuleHandle(null);
            _hookHandle = SetWindowsHookEx(WhKeyboardLl, _hookProc, hMod, 0);
        }
        finally
        {
            try { ready.Set(); } catch (ObjectDisposedException) { }
        }

        if (_hookHandle == IntPtr.Zero)
        {
            lock (_sync)
            {
                _thread = null;
                _threadId = 0;
            }
            return;
        }

        try
        {
            while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
            {
                if (msg.message == WmCheckLockKey)
                {
                    EvaluateLockKeyState(msg.wParam.ToInt32());
                }
            }
        }
        finally
        {
            var handle = _hookHandle;
            _hookHandle = IntPtr.Zero;
            if (handle != IntPtr.Zero)
            {
                _ = UnhookWindowsHookEx(handle);
            }
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (nCode >= 0 && lParam != IntPtr.Zero)
            {
                var msg = wParam.ToInt32();
                if (msg is WmKeyDown or WmSysKeyDown or WmKeyUp or WmSysKeyUp)
                {
                    var vk = (int)Marshal.PtrToStructure<KbdLlHookStruct>(lParam).VkCode;
                    if (vk is VkCapital or VkNumLock or VkScroll)
                    {
                        var threadId = _threadId;
                        if (threadId != 0)
                        {
                            // Defer state read until after CallNextHookEx completes so Win32
                            // commits the updated toggle bit and the hook callback stays minimal.
                            PostThreadMessage(threadId, WmCheckLockKey, new IntPtr(vk), IntPtr.Zero);
                        }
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

    private void EvaluateLockKeyState(int virtualKey)
    {
        var isOn = IsKeyOn(virtualKey);
        string? name = null;

        switch (virtualKey)
        {
            case VkCapital when isOn != _lastCaps:
                _lastCaps = isOn;
                name = "Caps Lock";
                break;

            case VkNumLock when isOn != _lastNum:
                _lastNum = isOn;
                name = "Num Lock";
                break;

            case VkScroll when isOn != _lastScroll:
                _lastScroll = isOn;
                name = "Scroll Lock";
                break;
        }

        if (name is not null)
        {
            try
            {
                LockKeyChanged?.Invoke(name, isOn);
            }
            catch
            {
                // Isolate listener exceptions from the watcher loop.
            }
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
        }

        Stop();
    }
}

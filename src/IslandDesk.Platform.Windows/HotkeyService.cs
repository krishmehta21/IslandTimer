using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace IslandDesk.Platform.Windows;

public sealed class HotkeyService : IDisposable
{
    public const uint ModAlt = 0x0001;
    public const uint ModControl = 0x0002;
    public const uint ModShift = 0x0004;
    public const uint ModWin = 0x0008;
    public const uint ModNoRepeat = 0x4000;
    public const uint VkSpace = 0x20;

    private const int WmHotkey = 0x0312;
    private const uint WmRegisterHotkey = 0x0401;
    private const uint WmQuit = 0x0012;

    private readonly ConcurrentDictionary<int, Action> _callbacks = new();
    private readonly ConcurrentDictionary<int, (uint Modifiers, uint Vk)> _registrations = new();
    private readonly List<(int Id, uint Modifiers, uint Vk)> _pending = [];
    private readonly ManualResetEventSlim _ready = new(false);

    private Thread? _thread;
    private uint _threadId;
    private int _nextId = 1;
    private volatile bool _disposed;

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
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out Msg lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    private static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    public void Start()
    {
        if (_disposed || _thread is not null) return;
        _thread = new Thread(MessageLoop) { IsBackground = true, Name = "IslandDesk.Hotkeys" };
        _thread.Start();
        _ready.Wait(TimeSpan.FromSeconds(2));
    }

    /// <summary>
    /// Registers a global hotkey with arbitrary Win32 modifiers (e.g. ModAlt | VkSpace,
    /// ModControl | ModAlt | key). ModNoRepeat is always applied to prevent key-repeat spam.
    /// </summary>
    public void Register(uint modifiers, uint vk, Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        if (_disposed) return;

        var effectiveModifiers = modifiers | ModNoRepeat;
        var id = Interlocked.Increment(ref _nextId);
        _callbacks[id] = callback;
        _registrations[id] = (effectiveModifiers, vk);

        uint threadId;
        lock (_pending)
        {
            threadId = _threadId;
            if (threadId == 0)
            {
                _pending.Add((id, effectiveModifiers, vk));
            }
        }

        if (threadId != 0)
        {
            PostThreadMessage(threadId, WmRegisterHotkey, new IntPtr(id), IntPtr.Zero);
        }
    }

    public void RegisterCtrlAlt(uint virtualKey, Action callback)
    {
        Register(ModControl | ModAlt, virtualKey, callback);
    }

    private void MessageLoop()
    {
        lock (_pending)
        {
            _threadId = GetCurrentThreadId();
            foreach (var item in _pending)
            {
                _ = RegisterHotKey(IntPtr.Zero, item.Id, item.Modifiers, item.Vk);
            }
            _pending.Clear();
        }

        try { _ready.Set(); } catch (ObjectDisposedException) { }

        try
        {
            while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
            {
                if (msg.message == WmRegisterHotkey)
                {
                    var id = msg.wParam.ToInt32();
                    if (_registrations.TryGetValue(id, out var reg))
                    {
                        _ = RegisterHotKey(IntPtr.Zero, id, reg.Modifiers, reg.Vk);
                    }
                }
                else if (msg.message == WmHotkey)
                {
                    var id = msg.wParam.ToInt32();
                    if (_callbacks.TryGetValue(id, out var cb))
                    {
                        try { cb(); } catch { }
                    }
                }
            }
        }
        finally
        {
            // UnregisterHotKey must run on the thread that registered thread-owned hotkeys.
            foreach (var id in _registrations.Keys)
            {
                _ = UnregisterHotKey(IntPtr.Zero, id);
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        uint threadId;
        lock (_pending)
        {
            threadId = _threadId;
            _pending.Clear();
        }

        if (threadId != 0)
        {
            PostThreadMessage(threadId, WmQuit, IntPtr.Zero, IntPtr.Zero);
        }

        _thread?.Join(TimeSpan.FromSeconds(1));
        _thread = null;
        _callbacks.Clear();
        _registrations.Clear();
        _ready.Dispose();
    }
}

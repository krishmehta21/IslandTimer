using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace IslandDesk.Platform.Windows;

public sealed class HotkeyService : IDisposable
{
    private const int WmHotkey = 0x0312;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModNoRepeat = 0x4000;

    private readonly ConcurrentDictionary<int, Action> _callbacks = new();
    private Thread? _thread;
    private uint _threadId;
    private int _nextId = 1;
    private bool _disposed;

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

    private readonly List<(int Id, uint Vk, Action Callback)> _pending = [];
    private readonly ManualResetEventSlim _ready = new(false);

    public void Start()
    {
        if (_thread is not null) return;
        _thread = new Thread(MessageLoop) { IsBackground = true, Name = "IslandDesk.Hotkeys" };
        _thread.Start();
        _ready.Wait(TimeSpan.FromSeconds(2));
    }

    public void RegisterCtrlAlt(uint virtualKey, Action callback)
    {
        var id = Interlocked.Increment(ref _nextId);
        _callbacks[id] = callback;
        lock (_pending)
        {
            _pending.Add((id, virtualKey, callback));
        }

        if (_threadId != 0)
        {
            PostThreadMessage(_threadId, 0x0401, new IntPtr(id), new IntPtr(virtualKey));
        }
    }

    private void MessageLoop()
    {
        _threadId = GetCurrentThreadId();
        lock (_pending)
        {
            foreach (var item in _pending)
            {
                RegisterHotKey(IntPtr.Zero, item.Id, ModControl | ModAlt | ModNoRepeat, item.Vk);
            }
        }
        _ready.Set();

        while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            if (msg.message == 0x0401)
            {
                RegisterHotKey(IntPtr.Zero, msg.wParam.ToInt32(), ModControl | ModAlt | ModNoRepeat, (uint)msg.lParam.ToInt32());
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

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var id in _callbacks.Keys)
        {
            UnregisterHotKey(IntPtr.Zero, id);
        }
        if (_threadId != 0)
        {
            PostThreadMessage(_threadId, 0x0012, IntPtr.Zero, IntPtr.Zero); // WM_QUIT
        }
        _ready.Dispose();
    }
}

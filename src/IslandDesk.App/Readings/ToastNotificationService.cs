using IslandDesk.Core.Events;
using IslandDesk.Platform.Windows;

namespace IslandDesk.App.Readings;

/// <summary>
/// Translates system/domain events (volume changes, Bluetooth connections,
/// lock key flips, and due tasks) into transient ToastEvent messages for the
/// Island pill alert banner.
/// </summary>
public sealed class ToastNotificationService : IDisposable
{
    private static readonly TimeSpan VolumeDuration = TimeSpan.FromMilliseconds(2500);
    private static readonly TimeSpan BluetoothDuration = TimeSpan.FromMilliseconds(3500);
    private static readonly TimeSpan LockKeyDuration = TimeSpan.FromMilliseconds(1800);
    private static readonly TimeSpan TaskDueDuration = TimeSpan.FromMinutes(10);

    private readonly IEventBus _eventBus;
    private readonly LockKeyWatcher? _lockKeyWatcher;
    private readonly BluetoothWatcher? _bluetoothWatcher;
    private readonly List<IDisposable> _subscriptions = [];
    private int _lastVolumeRounded = -1;
    private bool _lastMuted;
    private bool _hasVolumeBaseline;
    private bool _disposed;

    /// <summary>
    /// Set to true while the user is actively dragging the volume slider so
    /// continuous changes do not spam transient volume toasts.
    /// </summary>
    public bool SuppressVolumeToasts { get; set; }

    /// <summary>
    /// Suppresses all transient toast emissions when Quiet Mode is enabled.
    /// </summary>
    public bool QuietMode { get; set; }

    /// <summary>
    /// Suppresses all transient toast emissions when Streamer Mode is enabled
    /// so personal device names, task titles, and overlays stay off-stream.
    /// </summary>
    public bool StreamerMode { get; set; }

    private bool IsSuppressed => QuietMode || StreamerMode;

    public ToastNotificationService(
        IEventBus eventBus,
        LockKeyWatcher? lockKeyWatcher = null,
        BluetoothWatcher? bluetoothWatcher = null)
    {
        _eventBus = eventBus;
        _lockKeyWatcher = lockKeyWatcher;
        _bluetoothWatcher = bluetoothWatcher;

        _subscriptions.Add(_eventBus.Subscribe<VolumeChangedEvent>(OnVolumeChanged));
        _subscriptions.Add(_eventBus.Subscribe<TaskDueEvent>(OnTaskDue));

        if (_lockKeyWatcher is not null)
        {
            _lockKeyWatcher.LockKeyChanged += HandleLockKey;
        }

        if (_bluetoothWatcher is not null)
        {
            _bluetoothWatcher.DeviceConnectionChanged += HandleBluetooth;
        }
    }

    public void HandleLockKey(string keyName, bool isOn)
    {
        if (_disposed || IsSuppressed || string.IsNullOrWhiteSpace(keyName)) return;

        var title = $"{keyName} {(isOn ? "On" : "Off")}";
        var glyph = isOn ? "\uE72E" : "\uE785";
        _eventBus.Publish(new ToastEvent(title, string.Empty, glyph, LockKeyDuration));
    }

    public void HandleBluetooth(string deviceName, bool connected)
    {
        if (_disposed || IsSuppressed || string.IsNullOrWhiteSpace(deviceName)) return;

        var shortName = deviceName.Length > 24 ? deviceName[..23] + "…" : deviceName;
        var subtitle = connected ? "Connected" : "Disconnected";
        _eventBus.Publish(new ToastEvent(shortName, subtitle, "\uE702", BluetoothDuration));
    }

    private void OnVolumeChanged(VolumeChangedEvent evt)
    {
        if (_disposed) return;

        var rounded = (int)Math.Round(evt.VolumePercent);
        if (!_hasVolumeBaseline)
        {
            _hasVolumeBaseline = true;
            _lastVolumeRounded = rounded;
            _lastMuted = evt.IsMuted;
            return;
        }

        if (rounded == _lastVolumeRounded && evt.IsMuted == _lastMuted)
        {
            return;
        }

        _lastVolumeRounded = rounded;
        _lastMuted = evt.IsMuted;

        if (SuppressVolumeToasts || IsSuppressed)
        {
            return;
        }

        var title = evt.IsMuted ? "Volume Muted" : $"Volume {rounded}%";
        var glyph = evt.IsMuted ? "\uE74F" : "\uE767";
        _eventBus.Publish(new ToastEvent(title, string.Empty, glyph, VolumeDuration));
    }

    private void OnTaskDue(TaskDueEvent evt)
    {
        if (_disposed || IsSuppressed) return;

        var shortTitle = evt.Title.Length > 24 ? evt.Title[..23] + "…" : evt.Title;
        var subtitle = evt.DueAt.ToLocalTime().ToString("t");
        _eventBus.Publish(new ToastEvent($"Due: {shortTitle}", subtitle, "\uE787", TaskDueDuration));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_lockKeyWatcher is not null)
        {
            _lockKeyWatcher.LockKeyChanged -= HandleLockKey;
        }

        if (_bluetoothWatcher is not null)
        {
            _bluetoothWatcher.DeviceConnectionChanged -= HandleBluetooth;
        }

        foreach (var sub in _subscriptions)
        {
            sub.Dispose();
        }
        _subscriptions.Clear();
    }
}

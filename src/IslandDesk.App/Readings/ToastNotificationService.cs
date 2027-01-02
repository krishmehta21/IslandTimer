using IslandDesk.Core.Events;

namespace IslandDesk.App.Readings;

/// <summary>
/// Translates system/domain events (volume changes, due tasks) into transient
/// ToastEvent messages for the Island pill alert banner.
/// </summary>
public sealed class ToastNotificationService : IDisposable
{
    private readonly IEventBus _eventBus;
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

    public ToastNotificationService(IEventBus eventBus)
    {
        _eventBus = eventBus;
        _subscriptions.Add(_eventBus.Subscribe<VolumeChangedEvent>(OnVolumeChanged));
        _subscriptions.Add(_eventBus.Subscribe<TaskDueEvent>(OnTaskDue));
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

        if (SuppressVolumeToasts)
        {
            return;
        }

        var title = evt.IsMuted ? "Volume Muted" : $"Volume {rounded}%";
        var glyph = evt.IsMuted ? "\uE74F" : "\uE767";
        _eventBus.Publish(new ToastEvent(title, string.Empty, glyph, TimeSpan.FromMilliseconds(2500)));
    }

    private void OnTaskDue(TaskDueEvent evt)
    {
        if (_disposed) return;

        var shortTitle = evt.Title.Length > 24 ? evt.Title[..23] + "…" : evt.Title;
        var subtitle = evt.DueAt.ToLocalTime().ToString("t");
        _eventBus.Publish(new ToastEvent($"Due: {shortTitle}", subtitle, "\uE787", TimeSpan.FromMinutes(10)));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        foreach (var sub in _subscriptions)
        {
            sub.Dispose();
        }
        _subscriptions.Clear();
    }
}

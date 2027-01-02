using IslandDesk.Core.Readings;
using IslandDesk.Core.Settings;

namespace IslandDesk.Core.Events;

public interface IEventBus
{
    IDisposable Subscribe<TEvent>(Action<TEvent> handler);
    void Publish<TEvent>(TEvent evt);
}

public sealed record MediaChangedEvent(
    string Title,
    string Artist,
    string Album,
    bool IsPlaying,
    TimeSpan Position,
    TimeSpan Duration,
    byte[]? ThumbnailBytes);

public sealed record VolumeChangedEvent(float VolumePercent, bool IsMuted);

public sealed record BatteryChangedEvent(
    int Percentage,
    bool IsCharging,
    bool IsBatterySaver,
    TimeSpan? EstimatedRemaining);

public sealed record TaskDueEvent(Guid TaskId, string Title, DateTimeOffset DueAt);

public sealed record ThemeChangedEvent(ThemeSettings Theme);

public sealed record SettingsChangedEvent(AppSettings Settings);

public sealed record NavigateWidgetEvent(string WidgetId);

public sealed record ReadingUpdatedEvent(ReadingValue Value);

public sealed record FullscreenStateChangedEvent(bool IsFullscreen);

public sealed record ToastEvent(string Title, string Subtitle, string IconGlyph, TimeSpan Duration);

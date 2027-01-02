using IslandDesk.Core.Events;
using IslandDesk.Core.Readings;
using IslandDesk.Platform.Windows;

namespace IslandDesk.App.Readings;

public sealed class MediaReadingProvider : IIslandReadingProvider
{
    private readonly MediaSessionService _mediaSessionService;
    private readonly IEventBus _eventBus;
    private string _lastKey = string.Empty;
    private bool _lastPlaying;

    public MediaReadingProvider(MediaSessionService mediaSessionService, IEventBus eventBus)
    {
        _mediaSessionService = mediaSessionService;
        _eventBus = eventBus;
    }

    public string Id => "now-playing";
    public string DisplayName => "Now Playing";
    public TimeSpan Interval => TimeSpan.FromSeconds(2);
    public int Priority => 10;
    public ReadingValue? Current { get; private set; }

    public async Task<ReadingValue?> PollAsync(CancellationToken ct)
    {
        var media = await _mediaSessionService.GetCurrentAsync(ct).ConfigureAwait(false);
        if (media is null || string.IsNullOrWhiteSpace(media.Title))
        {
            if (_lastPlaying || !string.IsNullOrEmpty(_lastKey))
            {
                _lastKey = string.Empty;
                _lastPlaying = false;
                _eventBus.Publish(new MediaChangedEvent(string.Empty, string.Empty, string.Empty, false, TimeSpan.Zero, TimeSpan.Zero, null));
            }

            Current = new ReadingValue(Id, string.Empty, null, "\uE8D6", IsActive: false);
            return Current;
        }

        var key = $"{media.Title}|{media.Artist}|{(media.IsPlaying ? media.Position.Seconds : -1)}";
        var shouldPublish = !string.Equals(key, _lastKey, StringComparison.Ordinal) || media.IsPlaying != _lastPlaying;
        if (shouldPublish)
        {
            _lastKey = key;
            _lastPlaying = media.IsPlaying;
            _eventBus.Publish(media);
        }

        var shortTitle = media.Title.Length > 20 ? $"{media.Title[..19]}…" : media.Title;
        var value = new ReadingValue(
            ProviderId: Id,
            DisplayText: shortTitle,
            SecondaryText: media.Artist,
            IconGlyph: "\uE8D6",
            IsActive: true);

        var changed = Current is null ||
                      !string.Equals(Current.DisplayText, value.DisplayText, StringComparison.Ordinal) ||
                      Current.IsActive != value.IsActive;
        Current = value;
        return changed ? value : null;
    }

    public void OnClick()
    {
        _eventBus.Publish(new NavigateWidgetEvent("now-playing"));
    }
}

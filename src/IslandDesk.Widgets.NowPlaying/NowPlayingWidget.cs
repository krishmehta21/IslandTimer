using IslandDesk.Core.Events;
using IslandDesk.Core.Widgets;
using IslandDesk.Platform.Windows;

namespace IslandDesk.Widgets.NowPlaying;

public sealed class NowPlayingWidget : IWidget
{
    private readonly IEventBus _eventBus;
    private readonly MediaSessionService _mediaSessionService;
    private readonly AudioService _audioService;
    private readonly List<IDisposable> _subscriptions = [];

    private NowPlayingView? _view;
    private MediaChangedEvent? _lastMedia;
    private VolumeChangedEvent? _lastVolume;
    private bool _isActive;

    public NowPlayingWidget(
        IEventBus eventBus,
        MediaSessionService mediaSessionService,
        AudioService audioService)
    {
        _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        _mediaSessionService = mediaSessionService ?? throw new ArgumentNullException(nameof(mediaSessionService));
        _audioService = audioService ?? throw new ArgumentNullException(nameof(audioService));
    }

    public string Id => "now-playing";
    public string Title => "Now Playing";
    public string IconGlyph => "\uE8D6";
    public string[] SearchKeywords => ["music", "media", "audio", "song", "spotify"];
    public IWidgetSettingsSchema? SettingsSchema => null;

    public object CreateView()
    {
        _view = new NowPlayingView(_mediaSessionService, _audioService);

        if (_lastMedia is not null)
        {
            _view.ApplyMedia(_lastMedia);
        }

        if (_lastVolume is not null)
        {
            _view.ApplyVolume(_lastVolume);
        }
        else
        {
            var (volumePercent, isMuted) = _audioService.GetMasterVolume();
            _view.ApplyVolume(new VolumeChangedEvent(volumePercent, isMuted));
        }

        if (_isActive)
        {
            _ = RefreshInitialStateAsync();
        }

        return _view;
    }

    public void OnActivate()
    {
        if (_isActive)
        {
            return;
        }

        _isActive = true;
        DisposeSubscriptions();

        _subscriptions.Add(_eventBus.Subscribe<MediaChangedEvent>(OnMediaChanged));
        _subscriptions.Add(_eventBus.Subscribe<VolumeChangedEvent>(OnVolumeChanged));

        _ = RefreshInitialStateAsync();
    }

    public void OnDeactivate()
    {
        _isActive = false;
        DisposeSubscriptions();
    }

    private void OnMediaChanged(MediaChangedEvent evt)
    {
        _lastMedia = evt;
        _view?.ApplyMedia(evt);
    }

    private void OnVolumeChanged(VolumeChangedEvent evt)
    {
        _lastVolume = evt;
        _view?.ApplyVolume(evt);
    }

    private async Task RefreshInitialStateAsync()
    {
        var (volumePercent, isMuted) = _audioService.GetMasterVolume();
        var volumeEvt = new VolumeChangedEvent(volumePercent, isMuted);
        _lastVolume = volumeEvt;
        _view?.ApplyVolume(volumeEvt);

        var media = await _mediaSessionService.GetCurrentAsync().ConfigureAwait(false);
        if (media is not null && _isActive)
        {
            _lastMedia = media;
            _view?.ApplyMedia(media);
        }
    }

    private void DisposeSubscriptions()
    {
        foreach (var subscription in _subscriptions)
        {
            subscription.Dispose();
        }
        _subscriptions.Clear();
    }
}

using IslandDesk.Core.Events;
using IslandDesk.Core.Readings;
using IslandDesk.Platform.Windows;

namespace IslandDesk.App.Readings;

public sealed class VolumeReadingProvider : IIslandReadingProvider
{
    private readonly AudioService _audioService;
    private readonly IEventBus _eventBus;
    private int _lastRounded = -1;
    private bool _lastMuted;

    public VolumeReadingProvider(AudioService audioService, IEventBus eventBus)
    {
        _audioService = audioService;
        _eventBus = eventBus;
    }

    public string Id => "volume";
    public string DisplayName => "Volume";
    public TimeSpan Interval => TimeSpan.FromSeconds(1);
    public int Priority => 30;
    public ReadingValue? Current { get; private set; }

    public Task<ReadingValue?> PollAsync(CancellationToken ct)
    {
        var (volumePercent, isMuted) = _audioService.GetMasterVolume();
        var rounded = (int)Math.Round(volumePercent);
        if (rounded != _lastRounded || isMuted != _lastMuted)
        {
            _lastRounded = rounded;
            _lastMuted = isMuted;
            _eventBus.Publish(new VolumeChangedEvent(volumePercent, isMuted));
        }

        var value = new ReadingValue(
            ProviderId: Id,
            DisplayText: isMuted ? "Mute" : $"{rounded}%",
            SecondaryText: isMuted ? "Audio muted" : "Master volume",
            IconGlyph: isMuted ? "\uE74F" : "\uE767",
            IsActive: true);

        Current = value;
        return Task.FromResult<ReadingValue?>(value);
    }

    public void OnClick()
    {
        _audioService.ToggleMute();
    }
}

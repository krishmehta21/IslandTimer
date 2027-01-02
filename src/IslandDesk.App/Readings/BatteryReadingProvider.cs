using IslandDesk.Core.Events;
using IslandDesk.Core.Readings;
using IslandDesk.Platform.Windows;

namespace IslandDesk.App.Readings;

public sealed class BatteryReadingProvider : IIslandReadingProvider
{
    private readonly BatteryService _batteryService;
    private readonly IEventBus _eventBus;
    private int _lastPct = -1;
    private bool _lastCharging;

    public BatteryReadingProvider(BatteryService batteryService, IEventBus eventBus)
    {
        _batteryService = batteryService;
        _eventBus = eventBus;
    }

    public string Id => "battery";
    public string DisplayName => "Battery";
    public TimeSpan Interval => TimeSpan.FromSeconds(15);
    public int Priority => 20;
    public ReadingValue? Current { get; private set; }

    public Task<ReadingValue?> PollAsync(CancellationToken ct)
    {
        var (pct, isCharging, isSaver, remaining, hasBattery) = _batteryService.GetStatus();
        if (pct != _lastPct || isCharging != _lastCharging)
        {
            _lastPct = pct;
            _lastCharging = isCharging;
            _eventBus.Publish(new BatteryChangedEvent(pct, isCharging, isSaver, remaining));
        }

        var secondary = !hasBattery
            ? "AC Power"
            : isCharging
                ? "Charging"
                : remaining is { } rem
                    ? $"{(int)rem.TotalHours}h {rem.Minutes}m left"
                    : "On battery";

        var value = new ReadingValue(
            ProviderId: Id,
            DisplayText: hasBattery ? $"{pct}%" : "AC",
            SecondaryText: secondary,
            IconGlyph: isCharging ? "\uEBB5" : "\uE83F",
            IsActive: hasBattery);

        Current = value;
        return Task.FromResult<ReadingValue?>(value);
    }

    public void OnClick()
    {
    }
}

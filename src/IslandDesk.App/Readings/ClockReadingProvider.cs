using IslandDesk.Core.Readings;

namespace IslandDesk.App.Readings;

public sealed class ClockReadingProvider : IIslandReadingProvider
{
    public string Id => "clock";
    public string DisplayName => "Clock";
    public TimeSpan Interval => TimeSpan.FromSeconds(1);
    public int Priority => 40;
    public ReadingValue? Current { get; private set; }

    public Task<ReadingValue?> PollAsync(CancellationToken ct)
    {
        var now = DateTime.Now;
        var value = new ReadingValue(
            ProviderId: Id,
            DisplayText: now.ToString("h:mm tt"),
            SecondaryText: now.ToString("ddd, MMM d"),
            IconGlyph: "\uE823",
            IsActive: true);
        Current = value;
        return Task.FromResult<ReadingValue?>(value);
    }

    public void OnClick()
    {
    }
}

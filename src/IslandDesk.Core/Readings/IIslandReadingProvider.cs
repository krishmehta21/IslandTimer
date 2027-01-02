namespace IslandDesk.Core.Readings;

public sealed record ReadingValue(
    string ProviderId,
    string DisplayText,
    string? SecondaryText = null,
    string? IconGlyph = null,
    bool IsActive = true);

public interface IIslandReadingProvider
{
    string Id { get; }
    string DisplayName { get; }
    TimeSpan Interval { get; }
    int Priority { get; }
    ReadingValue? Current { get; }

    Task<ReadingValue?> PollAsync(CancellationToken ct);
    void OnClick();
}

public interface IReadingScheduler : IDisposable
{
    void Start();
    void Stop();
    void SetPaused(bool paused);
    IReadOnlyList<ReadingValue> GetOrderedReadings();
}

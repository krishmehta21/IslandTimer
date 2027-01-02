using IslandDesk.Core.Events;
using IslandDesk.Core.Readings;

namespace IslandDesk.Core.Services;

public sealed class ReadingScheduler : IReadingScheduler
{
    private readonly IReadOnlyList<IIslandReadingProvider> _providers;
    private readonly IEventBus _eventBus;
    private readonly Dictionary<string, DateTimeOffset> _nextDue = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _cts;
    private Task? _loopTask;
    private volatile bool _paused;

    public ReadingScheduler(IEnumerable<IIslandReadingProvider> providers, IEventBus eventBus)
    {
        _providers = providers.OrderBy(p => p.Priority).ToList();
        _eventBus = eventBus;
        var now = DateTimeOffset.UtcNow;
        foreach (var p in _providers)
        {
            _nextDue[p.Id] = now;
        }
    }

    public void Start()
    {
        if (_loopTask is not null) return;
        _cts = new CancellationTokenSource();
        _loopTask = RunLoopAsync(_cts.Token);
    }

    public void Stop()
    {
        _cts?.Cancel();
        _loopTask = null;
    }

    public void SetPaused(bool paused) => _paused = paused;

    public IReadOnlyList<ReadingValue> GetOrderedReadings() =>
        _providers
            .Select(p => p.Current)
            .Where(v => v is not null)
            .Cast<ReadingValue>()
            .ToList();

    private async Task RunLoopAsync(CancellationToken ct)
    {
        // Coalesced 250ms tick checks due providers without per-provider timers.
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
        while (!ct.IsCancellationRequested)
        {
            if (!_paused)
            {
                var now = DateTimeOffset.UtcNow;
                foreach (var provider in _providers)
                {
                    if (ct.IsCancellationRequested) break;
                    if (_nextDue[provider.Id] > now) continue;

                    _nextDue[provider.Id] = now + provider.Interval;
                    try
                    {
                        var val = await provider.PollAsync(ct).ConfigureAwait(false);
                        if (val is not null)
                        {
                            _eventBus.Publish(new ReadingUpdatedEvent(val));
                        }
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested)
                    {
                        break;
                    }
                    catch
                    {
                        // Provider errors are isolated so one failing sensor never stalls others.
                    }
                }
            }

            try
            {
                await timer.WaitForNextTickAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    public void Dispose()
    {
        Stop();
        _cts?.Dispose();
    }
}

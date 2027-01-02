using System.Collections.Concurrent;
using IslandDesk.Core.Events;

namespace IslandDesk.Core.Services;

public sealed class EventBus : IEventBus
{
    private readonly ConcurrentDictionary<Type, List<Delegate>> _handlers = new();
    private readonly object _lock = new();

    public IDisposable Subscribe<TEvent>(Action<TEvent> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        var list = _handlers.GetOrAdd(typeof(TEvent), _ => []);
        lock (_lock)
        {
            list.Add(handler);
        }

        return new Subscription(() =>
        {
            lock (_lock)
            {
                list.Remove(handler);
            }
        });
    }

    public void Publish<TEvent>(TEvent evt)
    {
        if (!_handlers.TryGetValue(typeof(TEvent), out var list))
        {
            return;
        }

        Delegate[] snapshot;
        lock (_lock)
        {
            if (list.Count == 0) return;
            snapshot = [.. list];
        }

        foreach (var d in snapshot)
        {
            if (d is Action<TEvent> action)
            {
                action(evt);
            }
        }
    }

    private sealed class Subscription(Action unsubscribe) : IDisposable
    {
        private int _disposed;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                unsubscribe();
            }
        }
    }
}

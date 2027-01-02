using IslandDesk.Core.Collections;
using IslandDesk.Core.Events;
using IslandDesk.Core.Services;
using IslandDesk.Core.Widgets;
using Xunit;

namespace IslandDesk.Tests;

public sealed class LruCacheTests
{
    [Fact]
    public void Set_EvictsLeastRecentlyUsed_WhenCapacityExceeded()
    {
        var cache = new LruCache<string, int>(2);
        cache.Set("a", 1);
        cache.Set("b", 2);
        Assert.True(cache.TryGet("a", out var valA));
        Assert.Equal(1, valA);

        cache.Set("c", 3); // evicts "b"
        Assert.False(cache.TryGet("b", out _));
        Assert.True(cache.TryGet("a", out _));
        Assert.True(cache.TryGet("c", out _));
        Assert.Equal(2, cache.Count);
    }
}

public sealed class EventBusTests
{
    [Fact]
    public void Publish_DeliversToSubscribers_AndRespectsDispose()
    {
        var bus = new EventBus();
        var received = new List<float>();
        var sub = bus.Subscribe<VolumeChangedEvent>(e => received.Add(e.VolumePercent));

        bus.Publish(new VolumeChangedEvent(42f, false));
        sub.Dispose();
        bus.Publish(new VolumeChangedEvent(80f, false));

        Assert.Single(received);
        Assert.Equal(42f, received[0]);
    }
}

public sealed class WidgetRegistryTests
{
    private sealed class DummyWidget(string id, string title, params string[] keywords) : IWidget
    {
        public string Id => id;
        public string Title => title;
        public string IconGlyph => "\uE8A5";
        public string[] SearchKeywords => keywords;
        public IWidgetSettingsSchema? SettingsSchema => null;
        public object CreateView() => new();
        public void OnActivate() { }
        public void OnDeactivate() { }
    }

    [Fact]
    public void Search_MatchesTitleIdAndKeywords()
    {
        var reg = new WidgetRegistry();
        reg.Register(new DummyWidget("now-playing", "Now Playing", "music", "audio"));
        reg.Register(new DummyWidget("calculator", "Calculator", "math", "calc"));

        Assert.Single(reg.Search("music"));
        Assert.Equal("calculator", reg.Search("math")[0].Id);
        Assert.Equal(2, reg.Search(null).Count);
    }
}

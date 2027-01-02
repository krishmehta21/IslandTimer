using IslandDesk.Core.Widgets;

namespace IslandDesk.Widgets.Network;

public sealed class NetworkWidget : IWidget, IDisposable
{
    private static readonly string[] Keywords =
    [
        "network",
        "internet",
        "wifi",
        "ethernet",
        "ip",
        "ipv4",
        "gateway",
        "dns",
        "ping",
        "speed",
        "throughput"
    ];

    private NetworkView? _view;

    public string Id => "network";
    public string Title => "Network";
    public string IconGlyph => "\uE774";
    public string[] SearchKeywords => Keywords;
    public IWidgetSettingsSchema? SettingsSchema => null;

    public object CreateView()
    {
        _view ??= new NetworkView();
        return _view;
    }

    public void OnActivate()
    {
        _view?.StartMonitoring();
    }

    public void OnDeactivate()
    {
        _view?.StopMonitoring();
    }

    public void Dispose()
    {
        _view?.StopMonitoring();
    }
}

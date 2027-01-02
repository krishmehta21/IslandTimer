using IslandDesk.Core.Widgets;

namespace IslandDesk.Widgets.HealthCheck;

public sealed class HealthCheckWidget : IWidget, IDisposable
{
    private static readonly string[] Keywords =
    [
        "health",
        "check",
        "score",
        "ram",
        "memory",
        "disk",
        "drive",
        "uptime",
        "temp",
        "diagnostics"
    ];

    private HealthCheckView? _view;

    public string Id => "health-check";
    public string Title => "Health Check";
    public string IconGlyph => "\uE95E";
    public string[] SearchKeywords => Keywords;
    public IWidgetSettingsSchema? SettingsSchema => null;

    public object CreateView()
    {
        _view ??= new HealthCheckView();
        return _view;
    }

    public void OnActivate()
    {
        _view?.RefreshReport();
    }

    public void OnDeactivate()
    {
        _view?.CancelPendingWork();
    }

    public void Dispose()
    {
        _view?.CancelPendingWork();
    }
}

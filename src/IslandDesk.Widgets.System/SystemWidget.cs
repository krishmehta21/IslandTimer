using IslandDesk.Core.Widgets;

namespace IslandDesk.Widgets.System;

public sealed class SystemWidget : IWidget, IDisposable
{
    private static readonly string[] Keywords = ["system", "cpu", "ram", "memory", "gpu", "battery", "health"];
    private SystemView? _view;

    public string Id => "system";
    public string Title => "System";
    public string IconGlyph => "\uE9D9";
    public string[] SearchKeywords => Keywords;
    public IWidgetSettingsSchema? SettingsSchema => null;

    public object CreateView()
    {
        _view ??= new SystemView();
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

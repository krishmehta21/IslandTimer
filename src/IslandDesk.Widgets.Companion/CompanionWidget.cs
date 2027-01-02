using IslandDesk.Core.Widgets;

namespace IslandDesk.Widgets.Companion;

public sealed class CompanionWidget : IWidget
{
    private static readonly string[] Keywords = ["companion", "cat", "pet", "pixel", "focus", "mood"];
    private CompanionView? _view;

    public string Id => "companion";
    public string Title => "Companion";
    public string IconGlyph => "\uEB51";
    public string[] SearchKeywords => Keywords;
    public IWidgetSettingsSchema? SettingsSchema => null;

    public object CreateView()
    {
        _view ??= new CompanionView();
        return _view;
    }

    public void OnActivate()
    {
        _view?.StartAmbient();
    }

    public void OnDeactivate()
    {
        _view?.StopAmbient();
    }
}

using IslandDesk.Core.Widgets;

namespace IslandDesk.Widgets.QuickLaunch;

public sealed class QuickLaunchWidget : IWidget
{
    private static readonly string[] Keywords =
    [
        "quick", "launch", "apps", "tools", "shortcuts", "terminal", "explorer", "settings", "folders"
    ];

    private QuickLaunchView? _view;

    public string Id => "quick-launch";
    public string Title => "Quick Launch";
    public string IconGlyph => "\uE71D";
    public string[] SearchKeywords => Keywords;
    public IWidgetSettingsSchema? SettingsSchema => null;

    public object CreateView()
    {
        _view ??= new QuickLaunchView();
        return _view;
    }

    public void OnActivate()
    {
        _view?.RefreshCustomItems();
    }

    public void OnDeactivate()
    {
    }
}

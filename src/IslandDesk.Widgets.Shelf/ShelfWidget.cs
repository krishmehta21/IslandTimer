using IslandDesk.Core.Widgets;

namespace IslandDesk.Widgets.Shelf;

public sealed class ShelfWidget : IWidget
{
    private static readonly string[] Keywords =
    [
        "shelf", "drop", "stage", "staging", "files", "folders", "drag", "paths", "temp"
    ];

    private ShelfView? _view;

    public string Id => "shelf";
    public string Title => "Shelf";
    public string IconGlyph => "\uE7B8";
    public string[] SearchKeywords => Keywords;
    public IWidgetSettingsSchema? SettingsSchema => null;

    public object CreateView()
    {
        _view ??= new ShelfView();
        return _view;
    }

    public void OnActivate()
    {
        _view?.RefreshSummary();
    }

    public void OnDeactivate()
    {
    }
}

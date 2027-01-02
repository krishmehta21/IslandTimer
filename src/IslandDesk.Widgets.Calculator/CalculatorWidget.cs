using IslandDesk.Core.Widgets;

namespace IslandDesk.Widgets.Calculator;

public sealed class CalculatorWidget : IWidget
{
    private static readonly string[] Keywords = ["calc", "math", "numbers"];
    private CalculatorView? _view;

    public string Id => "calculator";
    public string Title => "Calculator";
    public string IconGlyph => "\uE8EF";
    public string[] SearchKeywords => Keywords;
    public IWidgetSettingsSchema? SettingsSchema => null;

    public object CreateView()
    {
        _view ??= new CalculatorView();
        return _view;
    }

    public void OnActivate()
    {
        _view?.FocusInput();
    }

    public void OnDeactivate()
    {
    }
}

using IslandDesk.Core.Widgets;

namespace IslandDesk.Widgets.Timer;

public sealed class TimerWidget : IWidget
{
    private static readonly string[] Keywords = ["timer", "stopwatch", "pomodoro", "focus", "clock"];
    private TimerView? _view;

    public string Id => "timer";
    public string Title => "Timer";
    public string IconGlyph => "\uE916";
    public string[] SearchKeywords => Keywords;
    public IWidgetSettingsSchema? SettingsSchema => null;

    public object CreateView()
    {
        _view ??= new TimerView();
        return _view;
    }

    public void OnActivate()
    {
        _view?.RefreshUi();
    }

    public void OnDeactivate()
    {
    }
}

using IslandDesk.Core.Widgets;

namespace IslandDesk.Widgets.Calendar;

public sealed class CalendarWidget : IWidget
{
    private readonly CalendarEventStore _store;
    private CalendarView? _view;

    public CalendarWidget()
        : this(new CalendarEventStore())
    {
    }

    public CalendarWidget(CalendarEventStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    public string Id => "calendar";
    public string Title => "Calendar";
    public string IconGlyph => "\uE787";
    public string[] SearchKeywords => ["calendar", "events", "schedule", "meetings", "agenda"];
    public IWidgetSettingsSchema? SettingsSchema => null;

    public object CreateView()
    {
        _view ??= new CalendarView(_store);
        return _view;
    }

    public void OnActivate()
    {
        _view?.RefreshFromStore();
    }

    public void OnDeactivate()
    {
    }
}

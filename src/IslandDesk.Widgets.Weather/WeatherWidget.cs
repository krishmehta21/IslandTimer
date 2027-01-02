using IslandDesk.Core.Widgets;

namespace IslandDesk.Widgets.Weather;

public sealed class WeatherWidget : IWidget
{
    private readonly WeatherService _weatherService;
    private WeatherView? _view;

    public string Id => "weather";
    public string Title => "Weather";
    public string IconGlyph => "\uE753";
    public string[] SearchKeywords => ["weather", "forecast", "temperature", "rain", "wind"];
    public IWidgetSettingsSchema? SettingsSchema => null;

    public WeatherWidget() : this(new WeatherService())
    {
    }

    public WeatherWidget(WeatherService weatherService)
    {
        _weatherService = weatherService ?? throw new ArgumentNullException(nameof(weatherService));
    }

    public object CreateView()
    {
        _view = new WeatherView(_weatherService);
        return _view;
    }

    public void OnActivate()
    {
        _ = _view?.RefreshIfStaleAsync();
    }

    public void OnDeactivate()
    {
        _view?.CancelPendingFetch();
    }
}

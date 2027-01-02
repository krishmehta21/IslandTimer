using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace IslandDesk.Widgets.Weather;

public sealed record HourlyDisplayItem(string TimeLabel, string Glyph, string TempLabel);

public sealed record DailyDisplayItem(
    string DayLabel,
    string Glyph,
    string MinLabel,
    string MaxLabel,
    Thickness BarMargin,
    double BarWidth);

public sealed partial class WeatherView : UserControl
{
    private readonly WeatherService _weatherService;
    private CityLocation _currentCity;
    private WeatherSnapshot? _currentSnapshot;
    private bool _useFahrenheit = true;
    private CancellationTokenSource? _fetchCts;
    private CancellationTokenSource? _searchCts;

    public WeatherView(WeatherService weatherService)
    {
        _weatherService = weatherService;
        InitializeComponent();

        var cache = _weatherService.LoadCache();
        _useFahrenheit = cache.UseFahrenheit;
        UnitToggleButton.Content = _useFahrenheit ? "°F" : "°C";

        if (cache.Snapshot is not null)
        {
            _currentCity = cache.Snapshot.City;
            ApplySnapshot(cache.Snapshot);
        }
        else
        {
            _currentCity = WeatherService.PopularCities[0];
            ApplySnapshot(WeatherService.BuildOfflineFallback(_currentCity));
        }

        CitySearchBox.ItemsSource = WeatherService.PopularCities.ToList();
    }

    public async Task RefreshIfStaleAsync()
    {
        if (_currentSnapshot is { IsFromCache: false } snap &&
            DateTimeOffset.Now - snap.FetchedAt < TimeSpan.FromMinutes(15))
        {
            return;
        }

        await FetchWeatherAsync(_currentCity);
    }

    public void CancelPendingFetch()
    {
        _fetchCts?.Cancel();
        _searchCts?.Cancel();
    }

    private async Task FetchWeatherAsync(CityLocation city)
    {
        _fetchCts?.Cancel();
        _fetchCts?.Dispose();
        var cts = new CancellationTokenSource();
        _fetchCts = cts;

        StatusText.Text = "Updating...";
        try
        {
            var snapshot = await _weatherService.GetWeatherAsync(city, _useFahrenheit, cts.Token);
            if (cts.Token.IsCancellationRequested) return;
            ApplySnapshot(snapshot);
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
            StatusText.Text = "Offline";
        }
    }

    private void ApplySnapshot(WeatherSnapshot snapshot)
    {
        _currentSnapshot = snapshot;
        _currentCity = snapshot.City;

        CityTitleText.Text = snapshot.City.DisplayName;
        StatusText.Text = snapshot.IsFromCache ? "Offline / Cached" : $"Updated {snapshot.FetchedAt:t}";

        var (conditionLabel, glyph) = WeatherService.DescribeWeatherCode(snapshot.WeatherCode);
        HeroTempText.Text = FormatTemp(snapshot.TempCelsius);
        HeroConditionGlyph.Glyph = glyph;
        HeroConditionText.Text = conditionLabel;
        FeelsLikeText.Text = $"Feels like {FormatTemp(snapshot.FeelsLikeCelsius)}";
        WindHumidityText.Text = $"Wind {Math.Round(snapshot.WindKmh)} km/h · {snapshot.HumidityPercent}%";

        if (snapshot.Daily.Count > 0)
        {
            var today = snapshot.Daily[0];
            HighLowText.Text = $"H: {FormatTemp(today.MaxCelsius)}  L: {FormatTemp(today.MinCelsius)}";
        }
        else
        {
            HighLowText.Text = string.Empty;
        }

        HourlyItemsControl.ItemsSource = snapshot.Hourly
            .Select((h, idx) =>
            {
                var (_, hGlyph) = WeatherService.DescribeWeatherCode(h.WeatherCode);
                var label = idx == 0 ? "Now" : h.Time.ToString("h tt");
                return new HourlyDisplayItem(label, hGlyph, FormatTemp(h.TempCelsius));
            })
            .ToList();

        if (snapshot.Daily.Count > 0)
        {
            var weekMin = snapshot.Daily.Min(d => d.MinCelsius);
            var weekMax = snapshot.Daily.Max(d => d.MaxCelsius);
            var span = Math.Max(1.0, weekMax - weekMin);
            const double trackWidth = 100.0;

            var todayDate = DateOnly.FromDateTime(DateTime.Now);
            DailyItemsControl.ItemsSource = snapshot.Daily
                .Select(d =>
                {
                    var (_, dGlyph) = WeatherService.DescribeWeatherCode(d.WeatherCode);
                    var dayLabel = d.Date == todayDate ? "Today" : d.Date.ToString("ddd");
                    var left = Math.Clamp((d.MinCelsius - weekMin) / span * trackWidth, 0, trackWidth - 8);
                    var right = Math.Clamp((d.MaxCelsius - weekMin) / span * trackWidth, left + 8, trackWidth);
                    var barWidth = Math.Max(8, right - left);

                    return new DailyDisplayItem(
                        dayLabel,
                        dGlyph,
                        FormatTemp(d.MinCelsius),
                        FormatTemp(d.MaxCelsius),
                        new Thickness(left, 0, 0, 0),
                        barWidth);
                })
                .ToList();
        }
        else
        {
            DailyItemsControl.ItemsSource = Array.Empty<DailyDisplayItem>();
        }
    }

    private string FormatTemp(double celsius)
    {
        var value = _useFahrenheit ? (celsius * 9.0 / 5.0) + 32.0 : celsius;
        return $"{Math.Round(value)}°";
    }

    private void UnitToggleButton_Click(object sender, RoutedEventArgs e)
    {
        _useFahrenheit = !_useFahrenheit;
        UnitToggleButton.Content = _useFahrenheit ? "°F" : "°C";
        if (_currentSnapshot is not null)
        {
            _weatherService.SaveCache(_currentSnapshot, _useFahrenheit);
            ApplySnapshot(_currentSnapshot);
        }
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        _ = FetchWeatherAsync(_currentCity);
    }

    private async void CitySearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;

        _searchCts?.Cancel();
        _searchCts?.Dispose();
        var cts = new CancellationTokenSource();
        _searchCts = cts;

        try
        {
            await Task.Delay(250, cts.Token);
            var matches = await _weatherService.SearchCitiesAsync(sender.Text, cts.Token);
            if (!cts.Token.IsCancellationRequested)
            {
                sender.ItemsSource = matches.ToList();
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void CitySearchBox_SuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (args.SelectedItem is CityLocation city)
        {
            sender.Text = city.DisplayName;
            _ = FetchWeatherAsync(city);
        }
    }

    private async void CitySearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        if (args.ChosenSuggestion is CityLocation chosen)
        {
            _ = FetchWeatherAsync(chosen);
            return;
        }

        var query = args.QueryText?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(query)) return;

        var matches = await _weatherService.SearchCitiesAsync(query);
        if (matches.Count > 0)
        {
            sender.Text = matches[0].DisplayName;
            await FetchWeatherAsync(matches[0]);
        }
    }
}

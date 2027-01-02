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
    private const double DailyFixedColumnsAndSpacing = 48 + 24 + 36 + 36 + (8 * 4);
    private const double MinTrackWidth = 56.0;
    private const double MaxTrackWidth = 320.0;

    private readonly WeatherService _weatherService;
    private CityLocation _currentCity;
    private WeatherSnapshot? _currentSnapshot;
    private bool _useFahrenheit = true;
    private double _dailyTrackWidth = 140.0;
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

        StatusText.Text = "Updating";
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
        StatusText.Text = snapshot.IsFromCache ? "Cached" : $"Updated {snapshot.FetchedAt:t}";

        var (conditionLabel, _) = WeatherService.DescribeWeatherCode(snapshot.WeatherCode);
        var isNowNight = IsNightHour(DateTimeOffset.Now.Hour);
        HeroTempText.Text = FormatTemp(snapshot.TempCelsius);
        HeroConditionGlyph.Glyph = GetWeatherGlyph(snapshot.WeatherCode, isNowNight);
        HeroConditionText.Text = conditionLabel;
        FeelsLikeText.Text = $"Feels like {FormatTemp(snapshot.FeelsLikeCelsius)}";
        WindHumidityText.Text = $"Wind {Math.Round(snapshot.WindKmh)} km/h · {snapshot.HumidityPercent}%";

        if (snapshot.Daily.Count > 0)
        {
            var today = snapshot.Daily[0];
            HighLowText.Text = $"H {FormatTemp(today.MaxCelsius)} · L {FormatTemp(today.MinCelsius)}";
        }
        else
        {
            HighLowText.Text = string.Empty;
        }

        HourlyItemsControl.ItemsSource = snapshot.Hourly
            .Select((h, idx) =>
            {
                var hGlyph = GetWeatherGlyph(h.WeatherCode, IsNightHour(h.Time.Hour));
                var label = idx == 0 ? "Now" : h.Time.ToString("h tt");
                return new HourlyDisplayItem(label, hGlyph, FormatTemp(h.TempCelsius));
            })
            .ToList();

        UpdateDailyItems();
    }

    private void UpdateDailyItems()
    {
        if (_currentSnapshot is not { Daily.Count: > 0 } snapshot)
        {
            DailyItemsControl.ItemsSource = Array.Empty<DailyDisplayItem>();
            return;
        }

        var weekMin = snapshot.Daily.Min(d => d.MinCelsius);
        var weekMax = snapshot.Daily.Max(d => d.MaxCelsius);
        var span = Math.Max(1.0, weekMax - weekMin);
        var trackWidth = Math.Clamp(_dailyTrackWidth, MinTrackWidth, MaxTrackWidth);

        var todayDate = DateOnly.FromDateTime(DateTime.Now);
        DailyItemsControl.ItemsSource = snapshot.Daily
            .Select(d =>
            {
                var dGlyph = GetWeatherGlyph(d.WeatherCode);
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

    private void DailyItemsControl_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (double.IsNaN(e.NewSize.Width) || double.IsInfinity(e.NewSize.Width) || e.NewSize.Width <= 0)
        {
            return;
        }

        var available = Math.Clamp(e.NewSize.Width - DailyFixedColumnsAndSpacing, MinTrackWidth, MaxTrackWidth);
        if (Math.Abs(available - _dailyTrackWidth) >= 2.0)
        {
            _dailyTrackWidth = available;
            UpdateDailyItems();
        }
    }

    private static bool IsNightHour(int hour) => hour < 6 || hour >= 20;

    /// <summary>
    /// Maps WMO weather codes strictly to verified universal Segoe MDL2 Assets / Segoe Fluent Icons glyphs.
    /// </summary>
    private static string GetWeatherGlyph(int code, bool isNight = false) => code switch
    {
        0 => isNight ? "\uE708" : "\uE706",             // QuietHours (moon) / Brightness (sun)
        1 or 2 or 3 or 45 or 48 => "\uE753",            // Cloud
        >= 51 and <= 67 or >= 80 and <= 82 => "\uEB42", // Drop (drizzle / rain / showers)
        >= 71 and <= 77 or 85 or 86 => "\uE9CA",        // Frigid (snow / ice)
        95 or 96 or 99 => "\uE945",                     // LightningBolt (thunderstorm)
        _ => "\uE753"                                   // Cloud fallback
    };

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

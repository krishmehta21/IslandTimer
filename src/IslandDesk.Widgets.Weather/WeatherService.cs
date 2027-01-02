using System.Globalization;
using System.Net.Http;
using System.Text.Json;

namespace IslandDesk.Widgets.Weather;

public sealed record CityLocation(string Name, string Country, double Latitude, double Longitude)
{
    public string DisplayName => string.IsNullOrWhiteSpace(Country) ? Name : $"{Name}, {Country}";
    public override string ToString() => DisplayName;
}

public sealed record HourlyForecastItem(DateTimeOffset Time, double TempCelsius, int WeatherCode);

public sealed record DailyForecastItem(DateOnly Date, double MinCelsius, double MaxCelsius, int WeatherCode);

public sealed record WeatherSnapshot(
    CityLocation City,
    DateTimeOffset FetchedAt,
    double TempCelsius,
    double FeelsLikeCelsius,
    int HumidityPercent,
    double WindKmh,
    int WeatherCode,
    bool IsFromCache,
    IReadOnlyList<HourlyForecastItem> Hourly,
    IReadOnlyList<DailyForecastItem> Daily);

public sealed record WeatherCacheEnvelope(
    WeatherSnapshot? Snapshot,
    bool UseFahrenheit);

public sealed class WeatherService
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(8)
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public static IReadOnlyList<CityLocation> PopularCities { get; } =
    [
        new("San Francisco", "US", 37.7749, -122.4194),
        new("New York", "US", 40.7128, -74.0060),
        new("Seattle", "US", 47.6062, -122.3321),
        new("Austin", "US", 30.2672, -97.7431),
        new("Chicago", "US", 41.8781, -87.6298),
        new("London", "GB", 51.5072, -0.1276),
        new("Paris", "FR", 48.8566, 2.3522),
        new("Berlin", "DE", 52.5200, 13.4050),
        new("Tokyo", "JP", 35.6762, 139.6503),
        new("Singapore", "SG", 1.3521, 103.8198),
        new("Toronto", "CA", 43.6532, -79.3832),
        new("Sydney", "AU", -33.8688, 151.2093)
    ];

    private readonly string _cachePath;

    public WeatherService(string? cacheDirectory = null)
    {
        var dir = cacheDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "IslandDesk");
        Directory.CreateDirectory(dir);
        _cachePath = Path.Combine(dir, "weather-cache.json");
    }

    public WeatherCacheEnvelope LoadCache()
    {
        try
        {
            if (!File.Exists(_cachePath))
            {
                return new WeatherCacheEnvelope(null, UseFahrenheit: true);
            }

            var json = File.ReadAllText(_cachePath);
            var envelope = JsonSerializer.Deserialize<WeatherCacheEnvelope>(json, JsonOptions);
            return envelope ?? new WeatherCacheEnvelope(null, UseFahrenheit: true);
        }
        catch
        {
            return new WeatherCacheEnvelope(null, UseFahrenheit: true);
        }
    }

    public void SaveCache(WeatherSnapshot snapshot, bool useFahrenheit)
    {
        try
        {
            var dir = Path.GetDirectoryName(_cachePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var envelope = new WeatherCacheEnvelope(snapshot with { IsFromCache = true }, useFahrenheit);
            File.WriteAllText(_cachePath, JsonSerializer.Serialize(envelope, JsonOptions));
        }
        catch
        {
        }
    }

    public async Task<IReadOnlyList<CityLocation>> SearchCitiesAsync(string query, CancellationToken ct = default)
    {
        var trimmed = query.Trim();
        var localMatches = PopularCities
            .Where(c => string.IsNullOrEmpty(trimmed) ||
                        c.Name.Contains(trimmed, StringComparison.OrdinalIgnoreCase) ||
                        c.Country.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (trimmed.Length < 2)
        {
            return localMatches;
        }

        try
        {
            var url = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(trimmed)}&count=6&language=en&format=json";
            using var response = await Http.GetAsync(url, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return localMatches;
            }

            using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
            if (!doc.RootElement.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
            {
                return localMatches;
            }

            var remote = new List<CityLocation>();
            foreach (var item in results.EnumerateArray())
            {
                var name = item.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                var country = item.TryGetProperty("country_code", out var cc) ? cc.GetString() ?? "" : "";
                if (string.IsNullOrWhiteSpace(name)) continue;

                var lat = item.TryGetProperty("latitude", out var la) ? la.GetDouble() : 0;
                var lon = item.TryGetProperty("longitude", out var lo) ? lo.GetDouble() : 0;
                remote.Add(new CityLocation(name, country, lat, lon));
            }

            return remote.Count > 0 ? remote : localMatches;
        }
        catch
        {
            return localMatches;
        }
    }

    public async Task<WeatherSnapshot> GetWeatherAsync(CityLocation city, bool useFahrenheit, CancellationToken ct = default)
    {
        try
        {
            var lat = city.Latitude.ToString("F4", CultureInfo.InvariantCulture);
            var lon = city.Longitude.ToString("F4", CultureInfo.InvariantCulture);
            var url =
                $"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}" +
                "&current=temperature_2m,relative_humidity_2m,apparent_temperature,weather_code,wind_speed_10m" +
                "&hourly=temperature_2m,weather_code" +
                "&daily=weather_code,temperature_2m_max,temperature_2m_min" +
                "&timezone=auto&forecast_days=7";

            using var response = await Http.GetAsync(url, ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);

            var root = doc.RootElement;
            var current = root.GetProperty("current");
            var temp = current.GetProperty("temperature_2m").GetDouble();
            var feelsLike = current.GetProperty("apparent_temperature").GetDouble();
            var humidity = current.GetProperty("relative_humidity_2m").GetInt32();
            var wind = current.GetProperty("wind_speed_10m").GetDouble();
            var code = current.GetProperty("weather_code").GetInt32();

            var hourlyList = ParseHourly(root);
            var dailyList = ParseDaily(root);

            var snapshot = new WeatherSnapshot(
                city,
                DateTimeOffset.Now,
                temp,
                feelsLike,
                humidity,
                wind,
                code,
                IsFromCache: false,
                hourlyList,
                dailyList);

            SaveCache(snapshot, useFahrenheit);
            return snapshot;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            var cached = LoadCache().Snapshot;
            if (cached is not null && string.Equals(cached.City.Name, city.Name, StringComparison.OrdinalIgnoreCase))
            {
                return cached with { IsFromCache = true };
            }

            return BuildOfflineFallback(city);
        }
    }

    private static List<HourlyForecastItem> ParseHourly(JsonElement root)
    {
        var list = new List<HourlyForecastItem>();
        if (!root.TryGetProperty("hourly", out var hourly)) return list;

        var times = hourly.GetProperty("time");
        var temps = hourly.GetProperty("temperature_2m");
        var codes = hourly.GetProperty("weather_code");
        var now = DateTimeOffset.Now;

        var count = Math.Min(times.GetArrayLength(), Math.Min(temps.GetArrayLength(), codes.GetArrayLength()));
        for (var i = 0; i < count; i++)
        {
            if (!DateTimeOffset.TryParse(times[i].GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var dt))
            {
                continue;
            }

            if (dt < now.AddHours(-1)) continue;
            list.Add(new HourlyForecastItem(dt, temps[i].GetDouble(), codes[i].GetInt32()));
            if (list.Count >= 12) break;
        }

        return list;
    }

    private static List<DailyForecastItem> ParseDaily(JsonElement root)
    {
        var list = new List<DailyForecastItem>();
        if (!root.TryGetProperty("daily", out var daily)) return list;

        var times = daily.GetProperty("time");
        var mins = daily.GetProperty("temperature_2m_min");
        var maxs = daily.GetProperty("temperature_2m_max");
        var codes = daily.GetProperty("weather_code");

        var count = Math.Min(times.GetArrayLength(), Math.Min(mins.GetArrayLength(), Math.Min(maxs.GetArrayLength(), codes.GetArrayLength())));
        for (var i = 0; i < count && i < 7; i++)
        {
            if (!DateOnly.TryParse(times[i].GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                continue;
            }

            list.Add(new DailyForecastItem(date, mins[i].GetDouble(), maxs[i].GetDouble(), codes[i].GetInt32()));
        }

        return list;
    }

    public static WeatherSnapshot BuildOfflineFallback(CityLocation city)
    {
        var now = DateTimeOffset.Now;
        var baseTemp = 20.0; // 68°F
        var hourly = Enumerable.Range(0, 12)
            .Select(i => new HourlyForecastItem(
                new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, now.Offset).AddHours(i),
                baseTemp + Math.Sin(i * 0.5) * 3.0,
                i % 4 == 0 ? 2 : 1))
            .ToList();

        var today = DateOnly.FromDateTime(now.DateTime);
        var daily = Enumerable.Range(0, 7)
            .Select(i => new DailyForecastItem(
                today.AddDays(i),
                14.5 + (i % 3),
                22.0 + ((i + 1) % 3),
                i % 3 == 0 ? 2 : 0))
            .ToList();

        return new WeatherSnapshot(
            city,
            now,
            baseTemp,
            19.0,
            54,
            12.0,
            1,
            IsFromCache: true,
            hourly,
            daily);
    }

    public static (string Label, string Glyph) DescribeWeatherCode(int code) => code switch
    {
        0 => ("Clear", "\uE706"),
        1 or 2 => ("Partly Cloudy", "\uE753"),
        3 => ("Cloudy", "\uE753"),
        45 or 48 => ("Fog", "\uE9CA"),
        51 or 53 or 55 or 56 or 57 => ("Drizzle", "\uE9C0"),
        61 or 63 or 65 or 66 or 67 or 80 or 81 or 82 => ("Rain", "\uE9C0"),
        71 or 73 or 75 or 77 or 85 or 86 => ("Snow", "\uE9C8"),
        95 or 96 or 99 => ("Thunderstorm", "\uE945"),
        _ => ("Fair", "\uE753")
    };
}

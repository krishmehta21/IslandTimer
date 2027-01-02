using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace IslandDesk.Widgets.Calendar;

public sealed record CalendarEventItem(
    Guid Id,
    string Title,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly? EndTime = null,
    string? MeetingUrl = null,
    string AccentHex = "#FF7A59");

public sealed class CalendarEventStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static readonly string[] AccentPalette =
    [
        "#FF7A59",
        "#4CC9F0",
        "#A78BFA",
        "#34D399"
    ];

    private static readonly Regex MeetingUrlRegex = new(
        @"https?://[^\s<>""'\)\]]+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly string _filePath;

    public CalendarEventStore(string? filePath = null)
    {
        if (!string.IsNullOrWhiteSpace(filePath))
        {
            _filePath = filePath;
        }
        else
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            _filePath = Path.Combine(localAppData, "IslandDesk", "calendar-events.json");
        }
    }

    public IReadOnlyList<CalendarEventItem> Load()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return [];
            }

            var json = File.ReadAllText(_filePath);
            var items = JsonSerializer.Deserialize<List<CalendarEventItem>>(json, JsonOptions);
            return items is null ? [] : SortEvents(items);
        }
        catch
        {
            return [];
        }
    }

    public void Save(IEnumerable<CalendarEventItem> events)
    {
        try
        {
            var dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var sorted = SortEvents(events);
            var json = JsonSerializer.Serialize(sorted, JsonOptions);
            File.WriteAllText(_filePath, json);
        }
        catch
        {
            // Ignore persistence errors so UI stays responsive.
        }
    }

    public static IReadOnlyList<CalendarEventItem> SortEvents(IEnumerable<CalendarEventItem> events)
    {
        return events
            .OrderBy(e => e.Date)
            .ThenBy(e => e.StartTime)
            .ThenBy(e => e.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static string? DetectMeetingLink(params string?[] fields)
    {
        foreach (var field in fields)
        {
            if (string.IsNullOrWhiteSpace(field))
            {
                continue;
            }

            foreach (Match match in MeetingUrlRegex.Matches(field))
            {
                var url = match.Value.TrimEnd('.', ',', ';');
                if (IsSupportedMeetingHost(url))
                {
                    return url;
                }
            }
        }

        return null;
    }

    public static string GetMeetingProviderLabel(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return "Join";
        }

        if (url.Contains("teams.microsoft.com", StringComparison.OrdinalIgnoreCase) ||
            url.Contains("teams.live.com", StringComparison.OrdinalIgnoreCase))
        {
            return "Teams";
        }

        if (url.Contains("zoom.us", StringComparison.OrdinalIgnoreCase))
        {
            return "Zoom";
        }

        if (url.Contains("meet.google.com", StringComparison.OrdinalIgnoreCase))
        {
            return "Meet";
        }

        if (url.Contains("discord.gg", StringComparison.OrdinalIgnoreCase) ||
            url.Contains("discord.com", StringComparison.OrdinalIgnoreCase))
        {
            return "Discord";
        }

        return "Join";
    }

    public static IReadOnlyList<CalendarEventItem> ParseIcs(string icsContent)
    {
        if (string.IsNullOrWhiteSpace(icsContent))
        {
            return [];
        }

        // Unfold RFC 5545 folded lines (CRLF/LF followed by space or tab).
        var unfolded = icsContent
            .Replace("\r\n ", string.Empty, StringComparison.Ordinal)
            .Replace("\r\n\t", string.Empty, StringComparison.Ordinal)
            .Replace("\n ", string.Empty, StringComparison.Ordinal)
            .Replace("\n\t", string.Empty, StringComparison.Ordinal);

        var lines = unfolded.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
        var results = new List<CalendarEventItem>();

        var inEvent = false;
        string? summary = null;
        string? dtStartRaw = null;
        string? dtEndRaw = null;
        string? location = null;
        string? description = null;
        string? urlProp = null;

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (line.Equals("BEGIN:VEVENT", StringComparison.OrdinalIgnoreCase))
            {
                inEvent = true;
                summary = null;
                dtStartRaw = null;
                dtEndRaw = null;
                location = null;
                description = null;
                urlProp = null;
                continue;
            }

            if (line.Equals("END:VEVENT", StringComparison.OrdinalIgnoreCase))
            {
                if (inEvent && !string.IsNullOrWhiteSpace(summary) && TryParseIcsDateTime(dtStartRaw, out var date, out var start))
                {
                    TimeOnly? end = TryParseIcsDateTime(dtEndRaw, out _, out var parsedEnd) ? parsedEnd : null;
                    var meetingUrl = DetectMeetingLink(urlProp, location, description);
                    var accent = AccentPalette[results.Count % AccentPalette.Length];

                    results.Add(new CalendarEventItem(
                        Guid.NewGuid(),
                        UnescapeIcsText(summary),
                        date,
                        start,
                        end,
                        meetingUrl,
                        accent));
                }

                inEvent = false;
                continue;
            }

            if (!inEvent)
            {
                continue;
            }

            var colonIndex = line.IndexOf(':');
            if (colonIndex <= 0)
            {
                continue;
            }

            var keyPart = line[..colonIndex];
            var propName = keyPart.Split(';')[0].ToUpperInvariant();
            var value = line[(colonIndex + 1)..];

            switch (propName)
            {
                case "SUMMARY":
                    summary = value;
                    break;
                case "DTSTART":
                    dtStartRaw = value;
                    break;
                case "DTEND":
                    dtEndRaw = value;
                    break;
                case "LOCATION":
                    location = value;
                    break;
                case "DESCRIPTION":
                    description = value;
                    break;
                case "URL":
                    urlProp = value;
                    break;
            }
        }

        return results;
    }

    private static bool IsSupportedMeetingHost(string url)
    {
        return url.Contains("teams.microsoft.com", StringComparison.OrdinalIgnoreCase)
            || url.Contains("teams.live.com", StringComparison.OrdinalIgnoreCase)
            || url.Contains("zoom.us", StringComparison.OrdinalIgnoreCase)
            || url.Contains("meet.google.com", StringComparison.OrdinalIgnoreCase)
            || url.Contains("discord.gg", StringComparison.OrdinalIgnoreCase)
            || url.Contains("discord.com/channels", StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryParseIcsDateTime(string? raw, out DateOnly date, out TimeOnly time)
    {
        date = default;
        time = TimeOnly.MinValue;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var clean = raw.Trim();
        if (clean.EndsWith('Z') && DateTimeOffset.TryParseExact(
                clean,
                "yyyyMMdd'T'HHmmss'Z'",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out var utcDto))
        {
            var local = utcDto.ToLocalTime();
            date = DateOnly.FromDateTime(local.DateTime);
            time = TimeOnly.FromDateTime(local.DateTime);
            return true;
        }

        if (DateTime.TryParseExact(
                clean,
                ["yyyyMMdd'T'HHmmss", "yyyyMMdd'T'HHmm"],
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var localDt))
        {
            date = DateOnly.FromDateTime(localDt);
            time = TimeOnly.FromDateTime(localDt);
            return true;
        }

        if (DateOnly.TryParseExact(clean, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dateOnly))
        {
            date = dateOnly;
            time = new TimeOnly(9, 0);
            return true;
        }

        return false;
    }

    private static string UnescapeIcsText(string text)
    {
        return text
            .Replace("\\n", " ", StringComparison.OrdinalIgnoreCase)
            .Replace("\\,", ",", StringComparison.Ordinal)
            .Replace("\\;", ";", StringComparison.Ordinal)
            .Replace("\\\\", "\\", StringComparison.Ordinal)
            .Trim();
    }
}

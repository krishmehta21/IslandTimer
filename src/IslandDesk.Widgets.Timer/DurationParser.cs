using System.Globalization;
using System.Text.RegularExpressions;

namespace IslandDesk.Widgets.Timer;

/// <summary>
/// Parses natural duration strings (e.g. "5:00", "90s", "1h 20m", "25") and formats countdown/stopwatch values.
/// </summary>
public static partial class DurationParser
{
    [GeneratedRegex(@"(\d+(?:\.\d+)?)\s*(h|hr|hrs|hour|hours|m|min|mins|minute|minutes|s|sec|secs|second|seconds)\b", RegexOptions.IgnoreCase)]
    private static partial Regex UnitTokenRegex();

    public static bool TryParse(string? input, out TimeSpan duration)
    {
        duration = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var trimmed = input.Trim();

        // Colon format: mm:ss or hh:mm:ss
        if (trimmed.Contains(':'))
        {
            var parts = trimmed.Split(':', StringSplitOptions.TrimEntries);
            if (parts.Length == 2 &&
                int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var mins) &&
                int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var secs) &&
                mins >= 0 && secs >= 0)
            {
                duration = TimeSpan.FromMinutes(mins) + TimeSpan.FromSeconds(secs);
                return duration > TimeSpan.Zero;
            }

            if (parts.Length == 3 &&
                int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var hrs) &&
                int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var m) &&
                int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var s) &&
                hrs >= 0 && m >= 0 && s >= 0)
            {
                duration = TimeSpan.FromHours(hrs) + TimeSpan.FromMinutes(m) + TimeSpan.FromSeconds(s);
                return duration > TimeSpan.Zero;
            }

            return false;
        }

        // Natural unit tokens: "1h 20m", "90s", "25m"
        var matches = UnitTokenRegex().Matches(trimmed);
        if (matches.Count > 0)
        {
            double totalSeconds = 0;
            foreach (Match match in matches)
            {
                if (!double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || value < 0)
                {
                    return false;
                }

                var unit = char.ToLowerInvariant(match.Groups[2].Value[0]);
                totalSeconds += unit switch
                {
                    'h' => value * 3600,
                    'm' => value * 60,
                    's' => value,
                    _ => 0
                };
            }

            if (totalSeconds > 0 && totalSeconds <= 86400 * 7)
            {
                duration = TimeSpan.FromSeconds(totalSeconds);
                return true;
            }

            return false;
        }

        // Plain number defaults to minutes
        if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var plainMinutes) &&
            plainMinutes > 0 && plainMinutes <= 1440)
        {
            duration = TimeSpan.FromMinutes(plainMinutes);
            return true;
        }

        return false;
    }

    public static string FormatCountdown(TimeSpan remaining)
    {
        if (remaining < TimeSpan.Zero)
        {
            remaining = TimeSpan.Zero;
        }

        // Ceiling to whole seconds while running so 5:00 -> 4:59 feels natural
        var totalSeconds = (long)Math.Ceiling(remaining.TotalSeconds);
        var hours = totalSeconds / 3600;
        var minutes = (totalSeconds % 3600) / 60;
        var seconds = totalSeconds % 60;

        return hours > 0
            ? $"{hours:D2}:{minutes:D2}:{seconds:D2}"
            : $"{minutes:D2}:{seconds:D2}";
    }

    public static string FormatStopwatch(TimeSpan elapsed)
    {
        if (elapsed < TimeSpan.Zero)
        {
            elapsed = TimeSpan.Zero;
        }

        var centiseconds = elapsed.Milliseconds / 10;
        return elapsed.TotalHours >= 1
            ? $"{(int)elapsed.TotalHours:D2}:{elapsed.Minutes:D2}:{elapsed.Seconds:D2}.{centiseconds:D2}"
            : $"{elapsed.Minutes:D2}:{elapsed.Seconds:D2}.{centiseconds:D2}";
    }
}

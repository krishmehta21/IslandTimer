using System.Globalization;
using IslandDesk.Core.Events;
using IslandDesk.Core.Settings;
using IslandDesk.Core.Theming;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace IslandDesk.Theming;

public sealed class ThemeService : IThemeService
{
    private readonly IEventBus _eventBus;
    private readonly UISettings _uiSettings = new();

    public ThemeTokens CurrentTokens { get; private set; } = BuildTokens(new ThemeSettings(), systemAnimationsEnabled: true);

    public ThemeService(IEventBus eventBus)
    {
        _eventBus = eventBus;
    }

    public void ApplyTheme(ThemeSettings settings)
    {
        var animsEnabled = true;
        try { animsEnabled = _uiSettings.AnimationsEnabled; } catch { }
        CurrentTokens = BuildTokens(settings, animsEnabled);
        _eventBus.Publish(new ThemeChangedEvent(settings));
    }

    public static void ApplyToResources(ResourceDictionary resources, ThemeTokens tokens)
    {
        UpdateBrush(resources, "IslandSurfaceBrush", tokens.SurfaceHex);
        UpdateBrush(resources, "IslandPillSurfaceBrush", tokens.PillSurfaceHex);
        UpdateBrush(resources, "IslandCardBrush", tokens.CardSurfaceHex);
        UpdateBrush(resources, "IslandWarmCardBrush", tokens.WarmCardHex);
        UpdateBrush(resources, "IslandActiveRailBrush", tokens.ActiveRailHex);
        UpdateBrush(resources, "IslandSubtleBrush", tokens.SubtleSurfaceHex);
        UpdateBrush(resources, "IslandTrackBrush", tokens.TrackHex);
        UpdateBrush(resources, "IslandBorderBrush", tokens.BorderHex);
        UpdateBrush(resources, "IslandTextPrimaryBrush", tokens.TextPrimaryHex);
        UpdateBrush(resources, "IslandTextSecondaryBrush", tokens.TextSecondaryHex);
        UpdateBrush(resources, "IslandAccentBrush", tokens.AccentHex);
        UpdateBrush(resources, "IslandOnAccentBrush", tokens.OnAccentHex);

        // Specular top-down border gradient (crisp 1px liquid-glass rim)
        var specular = new LinearGradientBrush
        {
            StartPoint = new Windows.Foundation.Point(0.5, 0),
            EndPoint = new Windows.Foundation.Point(0.5, 1)
        };
        specular.GradientStops.Add(new GradientStop { Color = ParseColor(tokens.BorderTopHighlightHex), Offset = 0.0 });
        specular.GradientStops.Add(new GradientStop { Color = ParseColor(tokens.BorderHex), Offset = 1.0 });
        resources["IslandSpecularBorderBrush"] = specular;

        resources["IslandHubCornerRadius"] = new CornerRadius(tokens.HubCornerRadius);
        resources["IslandCardCornerRadius"] = new CornerRadius(tokens.CardCornerRadius);
    }

    private static void UpdateBrush(ResourceDictionary resources, string key, string hex)
    {
        var color = ParseColor(hex);
        if (resources.TryGetValue(key, out var existing) && existing is SolidColorBrush brush)
        {
            brush.Color = color;
        }
        else
        {
            resources[key] = new SolidColorBrush(color);
        }
    }

    public static ThemeTokens BuildTokens(ThemeSettings settings, bool systemAnimationsEnabled = true)
    {
        var effectiveMotion = systemAnimationsEnabled ? settings.Motion : MotionLevel.Off;
        var (fast, normal) = effectiveMotion switch
        {
            MotionLevel.Off => (TimeSpan.Zero, TimeSpan.Zero),
            MotionLevel.Calm => (TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(360)),
            MotionLevel.Lively => (TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(180)),
            _ => (TimeSpan.FromMilliseconds(140), TimeSpan.FromMilliseconds(240))
        };

        var accent = string.IsNullOrWhiteSpace(settings.AccentHex) ? "#FF7A59" : settings.AccentHex;
        var isTrueBlack = string.Equals(settings.ThemeId, "oled-black", StringComparison.OrdinalIgnoreCase);
        var isLight = string.Equals(settings.ThemeId, "light-glass", StringComparison.OrdinalIgnoreCase);

        if (isLight)
        {
            return new ThemeTokens(
                SurfaceHex: "#EBF5F5FA",
                PillSurfaceHex: "#E6FFFFFF",
                CardSurfaceHex: "#B8FFFFFF",
                WarmCardHex: "#D9FFF4F0",
                ActiveRailHex: "#1A000000",
                SubtleSurfaceHex: "#12000000",
                TrackHex: "#24000000",
                BorderHex: "#1F000000",
                BorderTopHighlightHex: "#FFFFFFFF",
                TextPrimaryHex: "#FF11131A",
                TextSecondaryHex: "#A6333845",
                AccentHex: accent,
                OnAccentHex: "#FFFFFFFF",
                IslandCornerRadius: 19,
                HubCornerRadius: 22,
                CardCornerRadius: 14,
                FastMotion: fast,
                NormalMotion: normal,
                IsLight: true);
        }

        return new ThemeTokens(
            SurfaceHex: isTrueBlack ? "#EB000000" : "#E817141D",
            PillSurfaceHex: isTrueBlack ? "#EB050508" : "#D917141D",
            CardSurfaceHex: isTrueBlack ? "#1EFFFFFF" : "#1AFFFFFF",
            WarmCardHex: isTrueBlack ? "#24281B22" : "#26331E26",
            ActiveRailHex: "#26FFFFFF",
            SubtleSurfaceHex: "#14FFFFFF",
            TrackHex: "#28FFFFFF",
            BorderHex: "#24FFFFFF",
            BorderTopHighlightHex: "#42FFFFFF",
            TextPrimaryHex: "#FFFFFFFF",
            TextSecondaryHex: "#A6E2DCF0",
            AccentHex: accent,
            OnAccentHex: "#FFFFFFFF",
            IslandCornerRadius: 19,
            HubCornerRadius: 22,
            CardCornerRadius: 14,
            FastMotion: fast,
            NormalMotion: normal,
            IsLight: false);
    }

    public static Color ParseColor(string hex)
    {
        var clean = hex.Trim().TrimStart('#');
        if (clean.Length == 6)
        {
            clean = "FF" + clean;
        }

        if (clean.Length != 8 || !uint.TryParse(clean, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var argb))
        {
            return Color.FromArgb(0xFF, 0xFF, 0x7A, 0x59);
        }

        return Color.FromArgb(
            (byte)((argb >> 24) & 0xFF),
            (byte)((argb >> 16) & 0xFF),
            (byte)((argb >> 8) & 0xFF),
            (byte)(argb & 0xFF));
    }
}

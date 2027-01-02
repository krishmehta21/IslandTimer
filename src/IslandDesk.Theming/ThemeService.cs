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
        UpdateBrush(resources, "IslandTextTertiaryBrush", tokens.IsLight ? "#943B4154" : "#94CFC8E0");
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

        var accent = string.IsNullOrWhiteSpace(settings.AccentHex) ? "#B89BE6" : settings.AccentHex;
        var accentColor = ParseColor(accent);
        var isTrueBlack = string.Equals(settings.ThemeId, "oled-black", StringComparison.OrdinalIgnoreCase);
        var isLight = string.Equals(settings.ThemeId, "light-glass", StringComparison.OrdinalIgnoreCase);

        if (isLight)
        {
            var lightBase = ParseColor("#DCF6F5FA");
            var lightTinted = SpectralColorMixer.Mix(lightBase, accentColor, 0.04);
            var lightWarm = SpectralColorMixer.Mix(ParseColor("#D8F4F0FA"), accentColor, 0.10);
            return new ThemeTokens(
                SurfaceHex: SpectralColorMixer.ToHex(lightTinted),
                PillSurfaceHex: "#E8F8F7FC",
                CardSurfaceHex: "#B8FFFFFF",
                WarmCardHex: SpectralColorMixer.ToHex(lightWarm),
                ActiveRailHex: "#1F14101C",
                SubtleSurfaceHex: "#1214101C",
                TrackHex: "#2414101C",
                BorderHex: "#2214101C",
                BorderTopHighlightHex: "#FFFFFFFF",
                TextPrimaryHex: "#FF14101C",
                TextSecondaryHex: "#DB2D283A",   // ~86% brightness role
                AccentHex: accent,
                OnAccentHex: "#FF14101C",
                IslandCornerRadius: 20,
                HubCornerRadius: 20,
                CardCornerRadius: 16,
                FastMotion: fast,
                NormalMotion: normal,
                IsLight: true);
        }

        // Spectral tinting: subtly infuse plum-violet glass with active accent + ambient time-of-day tone.
        var darkBase = isTrueBlack ? ParseColor("#EC05040A") : ParseColor("#B81F1A2E");
        var darkAmbient = isTrueBlack ? darkBase : SpectralColorMixer.ApplyAmbientTimeTint(darkBase, DateTime.Now, isLight: false);
        var darkSurface = isTrueBlack ? darkBase : SpectralColorMixer.Mix(darkAmbient, accentColor, 0.06);
        var darkWarm = SpectralColorMixer.Mix(isTrueBlack ? ParseColor("#2E241C2B") : ParseColor("#38402A42"), accentColor, 0.10);

        return new ThemeTokens(
            SurfaceHex: SpectralColorMixer.ToHex(darkSurface),
            PillSurfaceHex: isTrueBlack ? "#EE05040A" : "#C8191526",
            CardSurfaceHex: isTrueBlack ? "#20FFFFFF" : "#24FFFFFF",
            WarmCardHex: SpectralColorMixer.ToHex(darkWarm),
            ActiveRailHex: isTrueBlack ? "#2BFFFFFF" : "#30FFFFFF",
            SubtleSurfaceHex: isTrueBlack ? "#14FFFFFF" : "#18FFFFFF",
            TrackHex: isTrueBlack ? "#30FFFFFF" : "#34FFFFFF",
            BorderHex: isTrueBlack ? "#26FFFFFF" : "#2BFFFFFF",
            BorderTopHighlightHex: isTrueBlack ? "#66FFFFFF" : "#7AFFFFFF",
            TextPrimaryHex: "#FFFFFFFF",         // 100% brightness role
            TextSecondaryHex: "#DBEBE6F5",       // ~86% brightness role
            AccentHex: accent,
            OnAccentHex: "#FF14101C",
            IslandCornerRadius: 20,
            HubCornerRadius: 20,
            CardCornerRadius: 16,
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
            return Color.FromArgb(0xFF, 0xB8, 0x9B, 0xE6);
        }

        return Color.FromArgb(
            (byte)((argb >> 24) & 0xFF),
            (byte)((argb >> 16) & 0xFF),
            (byte)((argb >> 8) & 0xFF),
            (byte)(argb & 0xFF));
    }
}

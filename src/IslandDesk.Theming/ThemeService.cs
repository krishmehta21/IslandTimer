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
        UpdateBrush(resources, "IslandTextTertiaryBrush", tokens.IsLight ? "#944A5266" : "#94CFC7DF");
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

        var accent = string.IsNullOrWhiteSpace(settings.AccentHex) ? "#E28A7C" : settings.AccentHex;
        var accentColor = ParseColor(accent);
        var isTrueBlack = string.Equals(settings.ThemeId, "oled-black", StringComparison.OrdinalIgnoreCase);
        var isLight = string.Equals(settings.ThemeId, "light-glass", StringComparison.OrdinalIgnoreCase);

        if (isLight)
        {
            var lightBase = ParseColor("#DCF6F5FA");
            var lightTinted = SpectralColorMixer.Mix(lightBase, accentColor, 0.04);
            var lightWarm = SpectralColorMixer.Mix(ParseColor("#D8FFFFFF"), accentColor, 0.12);
            return new ThemeTokens(
                SurfaceHex: SpectralColorMixer.ToHex(lightTinted),
                PillSurfaceHex: "#E8FFFFFF",
                CardSurfaceHex: "#B5FFFFFF",
                WarmCardHex: SpectralColorMixer.ToHex(lightWarm),
                ActiveRailHex: "#1C000000",
                SubtleSurfaceHex: "#12000000",
                TrackHex: "#24000000",
                BorderHex: "#20000000",
                BorderTopHighlightHex: "#FFFFFFFF",
                TextPrimaryHex: "#FF11131A",
                TextSecondaryHex: "#DB262B38",   // ~86% brightness role
                AccentHex: accent,
                OnAccentHex: "#FF14121A",
                IslandCornerRadius: 20,
                HubCornerRadius: 20,
                CardCornerRadius: 16,
                FastMotion: fast,
                NormalMotion: normal,
                IsLight: true);
        }

        // Spectral tinting: subtly infuse glass surfaces with active accent + ambient time-of-day warmth.
        var darkBase = isTrueBlack ? ParseColor("#EC050508") : ParseColor("#C21B1726");
        var darkAmbient = isTrueBlack ? darkBase : SpectralColorMixer.ApplyAmbientTimeTint(darkBase, DateTime.Now, isLight: false);
        var darkSurface = isTrueBlack ? darkBase : SpectralColorMixer.Mix(darkAmbient, accentColor, 0.06);
        var darkWarm = SpectralColorMixer.Mix(isTrueBlack ? ParseColor("#2A241A22") : ParseColor("#383A2432"), accentColor, 0.14);

        return new ThemeTokens(
            SurfaceHex: SpectralColorMixer.ToHex(darkSurface),
            PillSurfaceHex: isTrueBlack ? "#EE050508" : "#D414111C",
            CardSurfaceHex: isTrueBlack ? "#1EFFFFFF" : "#1FFFFFFF",
            WarmCardHex: SpectralColorMixer.ToHex(darkWarm),
            ActiveRailHex: "#2BFFFFFF",
            SubtleSurfaceHex: "#14FFFFFF",
            TrackHex: "#30FFFFFF",
            BorderHex: "#24FFFFFF",
            BorderTopHighlightHex: "#66FFFFFF",
            TextPrimaryHex: "#FFFFFFFF",         // 100% brightness role
            TextSecondaryHex: "#DBEAE4F4",       // ~86% brightness role
            AccentHex: accent,
            OnAccentHex: "#FF17131E",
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
            return Color.FromArgb(0xFF, 0xFF, 0x7A, 0x59);
        }

        return Color.FromArgb(
            (byte)((argb >> 24) & 0xFF),
            (byte)((argb >> 16) & 0xFF),
            (byte)((argb >> 8) & 0xFF),
            (byte)(argb & 0xFF));
    }
}

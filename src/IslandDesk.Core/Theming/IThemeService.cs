using IslandDesk.Core.Settings;

namespace IslandDesk.Core.Theming;

public sealed record ThemeTokens(
    string SurfaceHex,
    string PillSurfaceHex,
    string CardSurfaceHex,
    string WarmCardHex,
    string ActiveRailHex,
    string SubtleSurfaceHex,
    string TrackHex,
    string BorderHex,
    string BorderTopHighlightHex,
    string TextPrimaryHex,
    string TextSecondaryHex,
    string AccentHex,
    string OnAccentHex,
    double IslandCornerRadius,
    double HubCornerRadius,
    double CardCornerRadius,
    TimeSpan FastMotion,
    TimeSpan NormalMotion,
    bool IsLight);

public interface IThemeService
{
    ThemeTokens CurrentTokens { get; }
    void ApplyTheme(ThemeSettings settings);
}

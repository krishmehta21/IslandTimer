using IslandDesk.Core.Settings;

namespace IslandDesk.Core.Theming;

/// <summary>
/// Immutable bundle of design tokens describing a complete Tessera visual look.
/// Color strings use <c>#AARRGGBB</c> (or <c>#RRGGBB</c>) hex notation for direct platform parsing.
/// </summary>
public sealed record LookPreset(
    string Id,
    string Name,
    string Description,
    bool IsLight,
    string SurfaceHex,
    string PillSurfaceHex,
    string CardSurfaceHex,
    string WarmCardHex,
    string BorderHex,
    string BorderTopHighlightHex,
    string TextPrimaryHex,
    string TextSecondaryHex,
    string AccentHex,
    string OnAccentHex,
    WallpaperMode WallpaperModeHint,
    double CornerRadiusDip,
    MotionLevel DefaultMotion);

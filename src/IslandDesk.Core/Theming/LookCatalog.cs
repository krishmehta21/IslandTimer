using IslandDesk.Core.Settings;

namespace IslandDesk.Core.Theming;

/// <summary>
/// Original catalogue of 18 curated Tessera looks built with perceptually tinted neutrals,
/// single deliberate accents, hairline borders, and verified WCAG contrast pairings.
/// </summary>
public static class LookCatalog
{
    private static readonly LookPreset[] Presets =
    [
        // Core Desktop Materials
        new(
            Id: "silk-plum",
            Name: "Silk Plum",
            Description: "Velvet plum glass with warm coral highlights and calm specular edges.",
            IsLight: false,
            SurfaceHex: "#D81A1522",
            PillSurfaceHex: "#E615111D",
            CardSurfaceHex: "#26F2E9F8",
            WarmCardHex: "#3C4B2C3E",
            BorderHex: "#28F5ECFC",
            BorderTopHighlightHex: "#66FFFFFF",
            TextPrimaryHex: "#FFF8F5FC",
            TextSecondaryHex: "#DBCBC2D8",
            AccentHex: "#FFE3897C",
            OnAccentHex: "#FF1F1214",
            WallpaperModeHint: WallpaperMode.AuroraSilk,
            CornerRadiusDip: 20,
            DefaultMotion: MotionLevel.Calm),

        new(
            Id: "liquid-glass",
            Name: "Liquid Glass",
            Description: "Translucent smoked glass with crisp specular rims and cool silver type.",
            IsLight: false,
            SurfaceHex: "#C813161C",
            PillSurfaceHex: "#DC101318",
            CardSurfaceHex: "#24EEF4FF",
            WarmCardHex: "#30263042",
            BorderHex: "#2EFFFFFF",
            BorderTopHighlightHex: "#80FFFFFF",
            TextPrimaryHex: "#FFF6F8FC",
            TextSecondaryHex: "#DBC1C9D8",
            AccentHex: "#FF7EC8FF",
            OnAccentHex: "#FF0B1926",
            WallpaperModeHint: WallpaperMode.AuroraSilk,
            CornerRadiusDip: 22,
            DefaultMotion: MotionLevel.Normal),

        new(
            Id: "material-tonal",
            Name: "Material Tonal",
            Description: "Soft tonal layers tinted in muted olive-stone with gentle spring motion.",
            IsLight: false,
            SurfaceHex: "#E0181C19",
            PillSurfaceHex: "#EC141815",
            CardSurfaceHex: "#292E3831",
            WarmCardHex: "#40343D2E",
            BorderHex: "#2AD6E2D5",
            BorderTopHighlightHex: "#54E7F2E6",
            TextPrimaryHex: "#FFF2F6F1",
            TextSecondaryHex: "#DBBBC8BA",
            AccentHex: "#FFA7D69B",
            OnAccentHex: "#FF122110",
            WallpaperModeHint: WallpaperMode.SolidGray,
            CornerRadiusDip: 24,
            DefaultMotion: MotionLevel.Lively),

        new(
            Id: "mica-slate",
            Name: "Mica Slate",
            Description: "Muted mineral slate tuned for long focus sessions and subtle depth.",
            IsLight: false,
            SurfaceHex: "#E21D2026",
            PillSurfaceHex: "#EE181B21",
            CardSurfaceHex: "#24E5EBF5",
            WarmCardHex: "#36283140",
            BorderHex: "#24E4EAF4",
            BorderTopHighlightHex: "#52FFFFFF",
            TextPrimaryHex: "#FFF2F4F8",
            TextSecondaryHex: "#DBB9C0CE",
            AccentHex: "#FF7BB0E8",
            OnAccentHex: "#FF0E1B2B",
            WallpaperModeHint: WallpaperMode.SolidGray,
            CornerRadiusDip: 16,
            DefaultMotion: MotionLevel.Normal),

        new(
            Id: "matte-charcoal",
            Name: "Matte Charcoal",
            Description: "Low-glare matte carbon built for OLED panels with quiet amber focus.",
            IsLight: false,
            SurfaceHex: "#F20B0B0D",
            PillSurfaceHex: "#F6070709",
            CardSurfaceHex: "#1FFFFFFF",
            WarmCardHex: "#342B2217",
            BorderHex: "#24FFFFFF",
            BorderTopHighlightHex: "#45F5E7D2",
            TextPrimaryHex: "#FFF5F3EF",
            TextSecondaryHex: "#DBC2BEB6",
            AccentHex: "#FFF0A85B",
            OnAccentHex: "#FF211408",
            WallpaperModeHint: WallpaperMode.OledBlack,
            CornerRadiusDip: 14,
            DefaultMotion: MotionLevel.Calm),

        new(
            Id: "neo-outline",
            Name: "Neo Outline",
            Description: "Warm drafting paper framed by crisp ink rules and ochre accents.",
            IsLight: true,
            SurfaceHex: "#F6F5F0E6",
            PillSurfaceHex: "#FCFAF6EE",
            CardSurfaceHex: "#FFFFFDF9",
            WarmCardHex: "#FFF2E6CD",
            BorderHex: "#E61A1815",
            BorderTopHighlightHex: "#FF1A1815",
            TextPrimaryHex: "#FF161412",
            TextSecondaryHex: "#DB3F3A32",
            AccentHex: "#FFE85A2A",
            OnAccentHex: "#FF14100E",
            WallpaperModeHint: WallpaperMode.SolidGray,
            CornerRadiusDip: 8,
            DefaultMotion: MotionLevel.Off),

        new(
            Id: "dot-mono",
            Name: "Dot Mono",
            Description: "Paper-bright monochrome inspired by pocket dot-matrix instruments.",
            IsLight: true,
            SurfaceHex: "#F8ECEFE9",
            PillSurfaceHex: "#FCF4F6F1",
            CardSurfaceHex: "#FFF8FAF5",
            WarmCardHex: "#FFE2E7DE",
            BorderHex: "#52181A17",
            BorderTopHighlightHex: "#99181A17",
            TextPrimaryHex: "#FF141614",
            TextSecondaryHex: "#DB3B403A",
            AccentHex: "#FF202420",
            OnAccentHex: "#FFF6F8F4",
            WallpaperModeHint: WallpaperMode.SolidGray,
            CornerRadiusDip: 10,
            DefaultMotion: MotionLevel.Off),

        new(
            Id: "arcade-grid",
            Name: "Arcade Grid",
            Description: "Midnight phosphor chassis with scanline geometry and crisp mint signals.",
            IsLight: false,
            SurfaceHex: "#EA0D1214",
            PillSurfaceHex: "#F2090D0F",
            CardSurfaceHex: "#2618292B",
            WarmCardHex: "#38172E28",
            BorderHex: "#4768E0B4",
            BorderTopHighlightHex: "#8079F2C6",
            TextPrimaryHex: "#FFECFFF7",
            TextSecondaryHex: "#DBA4D4C3",
            AccentHex: "#FF5EE6AD",
            OnAccentHex: "#FF071F15",
            WallpaperModeHint: WallpaperMode.OledBlack,
            CornerRadiusDip: 6,
            DefaultMotion: MotionLevel.Lively),

        // Atmospheric Worlds
        new(
            Id: "red-forest",
            Name: "Red Forest",
            Description: "Deep cedar shadows warmed by russet maple and hearth copper.",
            IsLight: false,
            SurfaceHex: "#E21F1211",
            PillSurfaceHex: "#EE190D0C",
            CardSurfaceHex: "#26F7DFD6",
            WarmCardHex: "#404A221B",
            BorderHex: "#2CE8A99A",
            BorderTopHighlightHex: "#5CF2BEB0",
            TextPrimaryHex: "#FFF9EFEC",
            TextSecondaryHex: "#DBD5B5AD",
            AccentHex: "#FFE3735E",
            OnAccentHex: "#FF210B07",
            WallpaperModeHint: WallpaperMode.CustomImage,
            CornerRadiusDip: 18,
            DefaultMotion: MotionLevel.Calm),

        new(
            Id: "peach-fog",
            Name: "Peach Fog",
            Description: "Soft apricot mist over warm linen with calm sepia ink.",
            IsLight: true,
            SurfaceHex: "#E8F7EBE3",
            PillSurfaceHex: "#F2FCF4EE",
            CardSurfaceHex: "#CCFFF9F4",
            WarmCardHex: "#E0F4DAC9",
            BorderHex: "#265C392A",
            BorderTopHighlightHex: "#D9FFFFFF",
            TextPrimaryHex: "#FF2B1C16",
            TextSecondaryHex: "#DB5B4136",
            AccentHex: "#FFAC4327",
            OnAccentHex: "#FFFFF9F6",
            WallpaperModeHint: WallpaperMode.AuroraSilk,
            CornerRadiusDip: 22,
            DefaultMotion: MotionLevel.Calm),

        new(
            Id: "neon-rain",
            Name: "Neon Rain",
            Description: "Wet midnight slate accented by cool cyan reflections.",
            IsLight: false,
            SurfaceHex: "#E00F161E",
            PillSurfaceHex: "#EC0B1117",
            CardSurfaceHex: "#24D8F0FF",
            WarmCardHex: "#38172E3B",
            BorderHex: "#3367D4E8",
            BorderTopHighlightHex: "#73A5EEFC",
            TextPrimaryHex: "#FFEDF9FD",
            TextSecondaryHex: "#DBA6C7D6",
            AccentHex: "#FF52D1E8",
            OnAccentHex: "#FF061B21",
            WallpaperModeHint: WallpaperMode.AuroraSilk,
            CornerRadiusDip: 16,
            DefaultMotion: MotionLevel.Lively),

        new(
            Id: "pink-sunset",
            Name: "Pink Sunset",
            Description: "Twilight berry haze warmed by soft blush and rose-gold tones.",
            IsLight: false,
            SurfaceHex: "#DC231622",
            PillSurfaceHex: "#EA1C111B",
            CardSurfaceHex: "#26FCE3EC",
            WarmCardHex: "#424F283A",
            BorderHex: "#2CF5BED3",
            BorderTopHighlightHex: "#66FFDCE8",
            TextPrimaryHex: "#FFFCF1F6",
            TextSecondaryHex: "#DBDAB9C8",
            AccentHex: "#FFF28DAE",
            OnAccentHex: "#FF240D16",
            WallpaperModeHint: WallpaperMode.AuroraSilk,
            CornerRadiusDip: 22,
            DefaultMotion: MotionLevel.Calm),

        new(
            Id: "snow-walk",
            Name: "Snow Walk",
            Description: "Clean winter alabaster with cool spruce ink and glacier highlights.",
            IsLight: true,
            SurfaceHex: "#E8EFF4F8",
            PillSurfaceHex: "#F2F7FAFC",
            CardSurfaceHex: "#D1FFFFFF",
            WarmCardHex: "#E0DEE9F2",
            BorderHex: "#241C3147",
            BorderTopHighlightHex: "#EBFFFFFF",
            TextPrimaryHex: "#FF13202E",
            TextSecondaryHex: "#DB394D61",
            AccentHex: "#FF2563A6",
            OnAccentHex: "#FFF7FBFF",
            WallpaperModeHint: WallpaperMode.CustomImage,
            CornerRadiusDip: 18,
            DefaultMotion: MotionLevel.Calm),

        new(
            Id: "old-roses",
            Name: "Old Roses",
            Description: "Muted heirloom rose and umber glass with quiet antique warmth.",
            IsLight: false,
            SurfaceHex: "#E221191D",
            PillSurfaceHex: "#EC1A1317",
            CardSurfaceHex: "#24F2E1E6",
            WarmCardHex: "#3E422931",
            BorderHex: "#28E3BCC8",
            BorderTopHighlightHex: "#59F2D4DD",
            TextPrimaryHex: "#FFF7EEF1",
            TextSecondaryHex: "#DBCDB6BE",
            AccentHex: "#FFD993A6",
            OnAccentHex: "#FF241117",
            WallpaperModeHint: WallpaperMode.CustomImage,
            CornerRadiusDip: 18,
            DefaultMotion: MotionLevel.Calm),

        new(
            Id: "violet-hour",
            Name: "Violet Hour",
            Description: "Blue-hour dusk indigo tinted with soft wisteria and pale moonlight.",
            IsLight: false,
            SurfaceHex: "#DE181629",
            PillSurfaceHex: "#EB121020",
            CardSurfaceHex: "#24E8E3FF",
            WarmCardHex: "#3C312952",
            BorderHex: "#2BC9BFFA",
            BorderTopHighlightHex: "#61E3DCFF",
            TextPrimaryHex: "#FFF4F2FD",
            TextSecondaryHex: "#DBC2BBD9",
            AccentHex: "#FFB49DF5",
            OnAccentHex: "#FF161029",
            WallpaperModeHint: WallpaperMode.AuroraSilk,
            CornerRadiusDip: 20,
            DefaultMotion: MotionLevel.Calm),

        new(
            Id: "deep-space",
            Name: "Deep Space",
            Description: "Near-zero luminance obsidian paired with cool starlight and subtle brass.",
            IsLight: false,
            SurfaceHex: "#F408090F",
            PillSurfaceHex: "#F804050A",
            CardSurfaceHex: "#1EE4E9FF",
            WarmCardHex: "#321E2036",
            BorderHex: "#24C8D4FF",
            BorderTopHighlightHex: "#52E0E7FF",
            TextPrimaryHex: "#FFF1F4FC",
            TextSecondaryHex: "#DBB2BACF",
            AccentHex: "#FFDFC07A",
            OnAccentHex: "#FF1D1606",
            WallpaperModeHint: WallpaperMode.OledBlack,
            CornerRadiusDip: 20,
            DefaultMotion: MotionLevel.Calm),

        new(
            Id: "rain-walk",
            Name: "Rain Walk",
            Description: "Overcast pine slate inspired by wet pavement and diffused afternoon light.",
            IsLight: false,
            SurfaceHex: "#E0141B1C",
            PillSurfaceHex: "#EC0F1516",
            CardSurfaceHex: "#24E1F0F0",
            WarmCardHex: "#3A213132",
            BorderHex: "#29A5C7C9",
            BorderTopHighlightHex: "#59CBE3E4",
            TextPrimaryHex: "#FFEEF5F5",
            TextSecondaryHex: "#DBAFC4C5",
            AccentHex: "#FF6FC2B8",
            OnAccentHex: "#FF0A1F1D",
            WallpaperModeHint: WallpaperMode.CustomImage,
            CornerRadiusDip: 18,
            DefaultMotion: MotionLevel.Calm),

        new(
            Id: "ink-samurai",
            Name: "Ink Samurai",
            Description: "Sumi ink charcoal anchored by crisp washi white and a vermilion seal.",
            IsLight: false,
            SurfaceHex: "#EC141312",
            PillSurfaceHex: "#F40E0D0C",
            CardSurfaceHex: "#22F5EFE6",
            WarmCardHex: "#38301B18",
            BorderHex: "#29EDE4D8",
            BorderTopHighlightHex: "#59FFF7EB",
            TextPrimaryHex: "#FFF8F4EC",
            TextSecondaryHex: "#DBC9C0B4",
            AccentHex: "#FFE56352",
            OnAccentHex: "#FF1A0705",
            WallpaperModeHint: WallpaperMode.OledBlack,
            CornerRadiusDip: 12,
            DefaultMotion: MotionLevel.Normal)
    ];

    private static readonly IReadOnlyList<LookPreset> ReadOnlyPresets = Array.AsReadOnly(Presets);

    /// <summary>
    /// Returns all 18 built-in Tessera look presets in catalogue order.
    /// </summary>
    public static IReadOnlyList<LookPreset> GetAll() => ReadOnlyPresets;

    /// <summary>
    /// Looks up a preset by its stable identifier (case-insensitive).
    /// Returns <see langword="null"/> when the identifier is blank or unknown.
    /// </summary>
    public static LookPreset? GetById(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        for (var i = 0; i < Presets.Length; i++)
        {
            if (string.Equals(Presets[i].Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return Presets[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Converts a <see cref="LookPreset"/> into a <see cref="ThemeSettings"/> payload
    /// ready for persistence or <see cref="IThemeService.ApplyTheme"/>.
    /// </summary>
    public static ThemeSettings ToThemeSettings(LookPreset look)
    {
        ArgumentNullException.ThrowIfNull(look);

        return new ThemeSettings
        {
            ThemeId = look.Id,
            AccentHex = look.AccentHex,
            Motion = look.DefaultMotion,
            EnableShadows = true
        };
    }
}

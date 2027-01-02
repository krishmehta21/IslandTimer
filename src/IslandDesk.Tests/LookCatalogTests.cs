using System.Globalization;
using System.Text.RegularExpressions;
using IslandDesk.Core.Theming;
using Xunit;

namespace IslandDesk.Tests;

public sealed class LookCatalogTests
{
    private static readonly Regex HexColorRegex = new(
        "^#(?:[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly string[] ExpectedLookNames =
    [
        "Silk Plum",
        "Liquid Glass",
        "Material Tonal",
        "Mica Slate",
        "Matte Charcoal",
        "Neo Outline",
        "Dot Mono",
        "Arcade Grid",
        "Red Forest",
        "Peach Fog",
        "Neon Rain",
        "Pink Sunset",
        "Snow Walk",
        "Old Roses",
        "Violet Hour",
        "Deep Space",
        "Rain Walk",
        "Ink Samurai"
    ];

    [Fact]
    public void GetAll_Contains18UniqueLooksWithExpectedNames()
    {
        var looks = LookCatalog.GetAll();
        Assert.Equal(18, looks.Count);

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var look in looks)
        {
            Assert.False(string.IsNullOrWhiteSpace(look.Id));
            Assert.False(string.IsNullOrWhiteSpace(look.Name));
            Assert.False(string.IsNullOrWhiteSpace(look.Description));
            Assert.DoesNotContain("!", look.Description, StringComparison.Ordinal);
            Assert.True(ids.Add(look.Id), $"Duplicate look id: {look.Id}");
        }

        var names = looks.Select(l => l.Name).ToHashSet(StringComparer.Ordinal);
        foreach (var expected in ExpectedLookNames)
        {
            Assert.Contains(expected, names);
        }
    }

    [Fact]
    public void GetById_MatchesCaseInsensitively_AndHandlesMissingOrBlank()
    {
        foreach (var look in LookCatalog.GetAll())
        {
            Assert.Equal(look, LookCatalog.GetById(look.Id));
            Assert.Equal(look, LookCatalog.GetById(look.Id.ToUpperInvariant()));
        }

        Assert.Null(LookCatalog.GetById("non-existent-look"));
        Assert.Null(LookCatalog.GetById(""));
        Assert.Null(LookCatalog.GetById("   "));
    }

    [Fact]
    public void AllLooks_HaveValidHexColorsAndGeometry()
    {
        foreach (var look in LookCatalog.GetAll())
        {
            AssertValidHex(look, nameof(look.SurfaceHex), look.SurfaceHex);
            AssertValidHex(look, nameof(look.PillSurfaceHex), look.PillSurfaceHex);
            AssertValidHex(look, nameof(look.CardSurfaceHex), look.CardSurfaceHex);
            AssertValidHex(look, nameof(look.WarmCardHex), look.WarmCardHex);
            AssertValidHex(look, nameof(look.BorderHex), look.BorderHex);
            AssertValidHex(look, nameof(look.BorderTopHighlightHex), look.BorderTopHighlightHex);
            AssertValidHex(look, nameof(look.TextPrimaryHex), look.TextPrimaryHex);
            AssertValidHex(look, nameof(look.TextSecondaryHex), look.TextSecondaryHex);
            AssertValidHex(look, nameof(look.AccentHex), look.AccentHex);
            AssertValidHex(look, nameof(look.OnAccentHex), look.OnAccentHex);

            Assert.InRange(look.CornerRadiusDip, 4.0, 32.0);
            Assert.True(Enum.IsDefined(look.WallpaperModeHint));
            Assert.True(Enum.IsDefined(look.DefaultMotion));
        }
    }

    [Fact]
    public void AllLooks_HaveReadableForegroundBackgroundContrast()
    {
        foreach (var look in LookCatalog.GetAll())
        {
            var backdrop = look.IsLight
                ? (R: 236.0, G: 238.0, B: 243.0)
                : (R: 18.0, G: 18.0, B: 22.0);

            var surface = Composite(ParseArgb(look.SurfaceHex), backdrop);
            var pill = Composite(ParseArgb(look.PillSurfaceHex), backdrop);
            var textPrimary = Composite(ParseArgb(look.TextPrimaryHex), surface);
            var textPrimaryOnPill = Composite(ParseArgb(look.TextPrimaryHex), pill);
            var textSecondary = Composite(ParseArgb(look.TextSecondaryHex), surface);

            var accentRaw = ParseArgb(look.AccentHex);
            var onAccentRaw = ParseArgb(look.OnAccentHex);
            var accentRgb = (accentRaw.R, accentRaw.G, accentRaw.B);
            var onAccentRgb = (onAccentRaw.R, onAccentRaw.G, onAccentRaw.B);

            var surfaceRaw = ParseArgb(look.SurfaceHex);
            var textPrimaryRaw = ParseArgb(look.TextPrimaryHex);
            var rawPrimaryContrast = ContrastRatio(
                (textPrimaryRaw.R, textPrimaryRaw.G, textPrimaryRaw.B),
                (surfaceRaw.R, surfaceRaw.G, surfaceRaw.B));

            Assert.True(
                ContrastRatio(textPrimary, surface) >= 7.0,
                $"{look.Id} TextPrimary on Surface contrast too low.");
            Assert.True(
                ContrastRatio(textPrimaryOnPill, pill) >= 7.0,
                $"{look.Id} TextPrimary on PillSurface contrast too low.");
            Assert.True(
                rawPrimaryContrast >= 7.0,
                $"{look.Id} opaque TextPrimary on Surface contrast too low.");
            Assert.True(
                ContrastRatio(textSecondary, surface) >= 4.5,
                $"{look.Id} TextSecondary on Surface contrast too low.");
            Assert.True(
                ContrastRatio(onAccentRgb, accentRgb) >= 4.5,
                $"{look.Id} OnAccent on Accent contrast too low.");
        }
    }

    [Fact]
    public void ToThemeSettings_RoundTripsThroughCatalog()
    {
        foreach (var look in LookCatalog.GetAll())
        {
            var settings = LookCatalog.ToThemeSettings(look);
            Assert.Equal(look.Id, settings.ThemeId);
            Assert.Equal(look.AccentHex, settings.AccentHex);
            Assert.Equal(look.DefaultMotion, settings.Motion);
            Assert.True(settings.EnableShadows);

            var resolved = LookCatalog.GetById(settings.ThemeId);
            Assert.Equal(look, resolved);
        }
    }

    [Fact]
    public void ToThemeSettings_ThrowsOnNull()
    {
        Assert.Throws<ArgumentNullException>(() => LookCatalog.ToThemeSettings(null!));
    }

    private static void AssertValidHex(LookPreset look, string tokenName, string value)
    {
        Assert.True(
            HexColorRegex.IsMatch(value),
            $"{look.Id}.{tokenName} has invalid hex value '{value}'.");
    }

    private static (double A, double R, double G, double B) ParseArgb(string hex)
    {
        var clean = hex.Trim().TrimStart('#');
        if (clean.Length == 6)
        {
            clean = "FF" + clean;
        }

        var value = uint.Parse(clean, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return (
            ((value >> 24) & 0xFF) / 255.0,
            (value >> 16) & 0xFF,
            (value >> 8) & 0xFF,
            value & 0xFF);
    }

    private static (double R, double G, double B) Composite(
        (double A, double R, double G, double B) fg,
        (double R, double G, double B) bg)
    {
        var inv = 1.0 - fg.A;
        return (
            fg.R * fg.A + bg.R * inv,
            fg.G * fg.A + bg.G * inv,
            fg.B * fg.A + bg.B * inv);
    }

    private static double ContrastRatio((double R, double G, double B) a, (double R, double G, double B) b)
    {
        var l1 = RelativeLuminance(a);
        var l2 = RelativeLuminance(b);
        if (l1 < l2)
        {
            (l1, l2) = (l2, l1);
        }

        return (l1 + 0.05) / (l2 + 0.05);
    }

    private static double RelativeLuminance((double R, double G, double B) rgb) =>
        0.2126 * ToLinear(rgb.R) + 0.7152 * ToLinear(rgb.G) + 0.0722 * ToLinear(rgb.B);

    private static double ToLinear(double channel)
    {
        var s = channel / 255.0;
        return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
    }
}

using Windows.UI;

namespace IslandDesk.Theming;

/// <summary>
/// Perceptual pigment-style color mixing inspired by Kubelka-Munk theory (spectral.js reference, MIT).
/// Original native C# implementation with zero external dependencies.
/// Used to tint glass surfaces subtly from the active wallpaper, accent, or album artwork,
/// plus gentle time-of-day ambient warmth.
/// </summary>
public static class SpectralColorMixer
{
    /// <summary>
    /// Mixes two colors in linear-light reflectance space so hues stay natural and muddy grays are avoided.
    /// </summary>
    public static Color Mix(Color a, Color b, double ratioB)
    {
        var t = Math.Clamp(ratioB, 0.0, 1.0);
        var inv = 1.0 - t;

        var ar = ToLinear(a.R);
        var ag = ToLinear(a.G);
        var ab = ToLinear(a.B);

        var br = ToLinear(b.R);
        var bg = ToLinear(b.G);
        var bb = ToLinear(b.B);

        // Soft geometric blend (approximates subtractive pigment tinting in linear light).
        var mr = Math.Pow(Math.Max(0.0001, ar), inv) * Math.Pow(Math.Max(0.0001, br), t);
        var mg = Math.Pow(Math.Max(0.0001, ag), inv) * Math.Pow(Math.Max(0.0001, bg), t);
        var mb = Math.Pow(Math.Max(0.0001, ab), inv) * Math.Pow(Math.Max(0.0001, bb), t);

        var alpha = (byte)Math.Clamp(Math.Round(a.A * inv + b.A * t), 0, 255);
        return Color.FromArgb(alpha, FromLinear(mr), FromLinear(mg), FromLinear(mb));
    }

    /// <summary>
    /// Blends a subtle ambient time-of-day shift into a base glass surface color.
    /// </summary>
    public static Color ApplyAmbientTimeTint(Color baseSurface, DateTime localTime, bool isLight)
    {
        if (isLight) return baseSurface;

        var hour = localTime.Hour + localTime.Minute / 60.0;
        var ambient = hour switch
        {
            >= 6 and < 11 => Color.FromArgb(baseSurface.A, 0x1D, 0x20, 0x30),   // Crisp morning slate-indigo
            >= 11 and < 17 => Color.FromArgb(baseSurface.A, 0x1B, 0x19, 0x24),  // Balanced neutral charcoal
            >= 17 and < 21 => Color.FromArgb(baseSurface.A, 0x28, 0x19, 0x24),  // Warm evening rose-plum
            _ => Color.FromArgb(baseSurface.A, 0x15, 0x13, 0x22)                // Deep night indigo-plum
        };

        return Mix(baseSurface, ambient, 0.35);
    }

    public static string ToHex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

    private static double ToLinear(byte channel)
    {
        var s = channel / 255.0;
        return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
    }

    private static byte FromLinear(double linear)
    {
        var s = linear <= 0.0031308
            ? linear * 12.92
            : 1.055 * Math.Pow(Math.Clamp(linear, 0.0, 1.0), 1.0 / 2.4) - 0.055;
        return (byte)Math.Clamp(Math.Round(s * 255.0), 0, 255);
    }
}

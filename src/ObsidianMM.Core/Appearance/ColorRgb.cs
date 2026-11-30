using System.Globalization;

namespace ObsidianMM.Core.Appearance;

/// <summary>
/// An opaque sRGB colour with WCAG 2.2 relative-luminance and contrast-ratio helpers. No UI dependency.
/// </summary>
public readonly record struct ColorRgb(byte R, byte G, byte B)
{
    public static ColorRgb Black { get; } = new(0, 0, 0);

    public static ColorRgb White { get; } = new(255, 255, 255);

    /// <summary>Parses <c>#RRGGBB</c> (the leading '#' is optional).</summary>
    public static ColorRgb Parse(string hex)
    {
        ArgumentNullException.ThrowIfNull(hex);
        var s = hex.StartsWith('#') ? hex[1..] : hex;
        if (s.Length != 6 || !int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value))
        {
            throw new FormatException($"Expected a colour in #RRGGBB form, got '{hex}'.");
        }

        return new ColorRgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
    }

    public string ToHex() => string.Create(CultureInfo.InvariantCulture, $"#{R:X2}{G:X2}{B:X2}");

    public override string ToString() => ToHex();

    /// <summary>Linear interpolation towards <paramref name="other"/>; 0 returns this colour, 1 returns <paramref name="other"/>.</summary>
    public ColorRgb Mix(ColorRgb other, double amount)
    {
        var t = Math.Clamp(amount, 0, 1);
        return new ColorRgb(Lerp(R, other.R, t), Lerp(G, other.G, t), Lerp(B, other.B, t));
    }

    /// <summary>WCAG relative luminance (0 for black, 1 for white).</summary>
    public double RelativeLuminance =>
        (0.2126 * Channel(R)) + (0.7152 * Channel(G)) + (0.0722 * Channel(B));

    /// <summary>WCAG contrast ratio between two colours, from 1 to 21.</summary>
    public static double ContrastRatio(ColorRgb a, ColorRgb b)
    {
        var la = a.RelativeLuminance;
        var lb = b.RelativeLuminance;
        var (hi, lo) = la >= lb ? (la, lb) : (lb, la);
        return (hi + 0.05) / (lo + 0.05);
    }

    private static byte Lerp(byte a, byte b, double t) => (byte)Math.Round(a + ((b - a) * t));

    private static double Channel(byte value)
    {
        var c = value / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
}

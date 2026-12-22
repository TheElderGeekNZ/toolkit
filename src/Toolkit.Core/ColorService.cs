using System.Globalization;

namespace Toolkit.Core;

public static class ColorService
{
    public static CoreResult<ColorValue> Parse(string text)
    {
        var value = text.Trim();
        if (TryHex(value, out var hex))
            return CoreResult<ColorValue>.Success(hex);
        if (TryRgb(value, out var rgb))
            return CoreResult<ColorValue>.Success(rgb);
        if (TryHsl(value, out var hsl))
            return CoreResult<ColorValue>.Success(hsl);
        return CoreResult<ColorValue>.Fail("The color could not be read.");
    }

    public static ColorValue FromRgb(byte r, byte g, byte b) => new(r, g, b);

    public static IReadOnlyList<string> Remember(IReadOnlyList<string> history, string hex)
    {
        var next = hex.ToUpperInvariant();
        var kept = new List<string> { next };
        foreach (var item in history)
        {
            if (!string.Equals(item, next, StringComparison.OrdinalIgnoreCase))
                kept.Add(item.ToUpperInvariant());
            if (kept.Count == 20)
                break;
        }
        return kept;
    }

    internal static void ToHsl(byte r, byte g, byte b, out int h, out int s, out int l)
    {
        var rf = r / 255d;
        var gf = g / 255d;
        var bf = b / 255d;
        var max = Math.Max(rf, Math.Max(gf, bf));
        var min = Math.Min(rf, Math.Min(gf, bf));
        var light = (max + min) / 2d;
        double hue = 0;
        double sat = 0;
        if (max != min)
        {
            var delta = max - min;
            sat = light > 0.5 ? delta / (2d - max - min) : delta / (max + min);
            if (max == rf)
                hue = (gf - bf) / delta + (gf < bf ? 6 : 0);
            else if (max == gf)
                hue = (bf - rf) / delta + 2;
            else
                hue = (rf - gf) / delta + 4;
            hue *= 60;
        }

        h = (int)Math.Round(hue, MidpointRounding.AwayFromZero);
        s = (int)Math.Round(sat * 100d, MidpointRounding.AwayFromZero);
        l = (int)Math.Round(light * 100d, MidpointRounding.AwayFromZero);
        if (h == 360)
            h = 0;
    }

    private static bool TryHex(string value, out ColorValue color)
    {
        color = new ColorValue(0, 0, 0);
        if (value.Length is not (4 or 7) || value[0] != '#')
            return false;
        var digits = value[1..];
        foreach (var c in digits)
        {
            if (c is not (>= '0' and <= '9' or >= 'A' and <= 'F' or >= 'a' and <= 'f'))
                return false;
        }

        if (digits.Length == 3)
            digits = string.Concat(digits[0], digits[0], digits[1], digits[1], digits[2], digits[2]);
        if (!byte.TryParse(digits[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r) ||
            !byte.TryParse(digits[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g) ||
            !byte.TryParse(digits[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b))
            return false;
        color = new ColorValue(r, g, b);
        return true;
    }

    private static bool TryRgb(string value, out ColorValue color)
    {
        color = new ColorValue(0, 0, 0);
        var parts = Split(value);
        if (parts.Length != 3)
            return false;
        if (!byte.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var r) ||
            !byte.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var g) ||
            !byte.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var b))
            return false;
        color = new ColorValue(r, g, b);
        return true;
    }

    private static bool TryHsl(string value, out ColorValue color)
    {
        color = new ColorValue(0, 0, 0);
        var parts = Split(value);
        if (parts.Length != 3 || !parts[1].EndsWith('%') || !parts[2].EndsWith('%'))
            return false;
        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var h) ||
            !int.TryParse(parts[1][..^1], NumberStyles.None, CultureInfo.InvariantCulture, out var s) ||
            !int.TryParse(parts[2][..^1], NumberStyles.None, CultureInfo.InvariantCulture, out var l))
            return false;
        if (h is < 0 or > 360 || s is < 0 or > 100 || l is < 0 or > 100)
            return false;
        if (h == 360)
            h = 0;
        color = FromHsl(h, s, l);
        return true;
    }

    private static ColorValue FromHsl(int h, int s, int l)
    {
        var hue = h / 360d;
        var sat = s / 100d;
        var light = l / 100d;
        if (sat == 0)
        {
            var gray = (byte)Math.Round(light * 255d, MidpointRounding.AwayFromZero);
            return new ColorValue(gray, gray, gray);
        }

        var q = light < 0.5 ? light * (1 + sat) : light + sat - light * sat;
        var p = 2 * light - q;
        return new ColorValue(Channel(p, q, hue + 1d / 3d), Channel(p, q, hue), Channel(p, q, hue - 1d / 3d));
    }

    private static byte Channel(double p, double q, double t)
    {
        if (t < 0) t += 1;
        if (t > 1) t -= 1;
        double value;
        if (t < 1d / 6d) value = p + (q - p) * 6d * t;
        else if (t < 1d / 2d) value = q;
        else if (t < 2d / 3d) value = p + (q - p) * (2d / 3d - t) * 6d;
        else value = p;
        return (byte)Math.Round(value * 255d, MidpointRounding.AwayFromZero);
    }

    private static string[] Split(string value) =>
        value.Split(',', StringSplitOptions.TrimEntries);
}
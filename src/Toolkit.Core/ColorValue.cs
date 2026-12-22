using System.Globalization;

namespace Toolkit.Core;

public sealed record ColorValue(byte R, byte G, byte B)
{
    public string Hex => $"#{R:X2}{G:X2}{B:X2}";

    public string RgbText =>
        R.ToString(CultureInfo.InvariantCulture) + ", " +
        G.ToString(CultureInfo.InvariantCulture) + ", " +
        B.ToString(CultureInfo.InvariantCulture);

    public string HslText
    {
        get
        {
            ColorService.ToHsl(R, G, B, out var h, out var s, out var l);
            return h.ToString(CultureInfo.InvariantCulture) + ", " +
                   s.ToString(CultureInfo.InvariantCulture) + "%, " +
                   l.ToString(CultureInfo.InvariantCulture) + "%";
        }
    }
}
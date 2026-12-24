using System.Globalization;

namespace Toolkit.Core;

public static class ScreenshotService
{
    private static readonly string[] Colors = ["Red", "Orange", "Yellow", "Green", "Blue", "Black"];

    public static CoreResult<string> ParseColor(string color)
    {
        if (string.IsNullOrWhiteSpace(color))
            return CoreResult<string>.Fail("That markup color is not supported.");
        var trimmed = color.Trim();
        foreach (var name in Colors)
        {
            if (name.Equals(trimmed, StringComparison.OrdinalIgnoreCase))
                return CoreResult<string>.Success(name);
        }

        return CoreResult<string>.Fail("That markup color is not supported.");
    }

    public static CoreResult<int> ParseThickness(int thickness)
    {
        if (thickness is 2 or 4 or 8)
            return CoreResult<int>.Success(thickness);
        return CoreResult<int>.Fail("That markup thickness is not supported.");
    }

    public static ScreenshotRect ClampRegion(ScreenshotRect region, ScreenshotRect desktop)
    {
        var left = region.Width < 0 ? region.X + region.Width : region.X;
        var top = region.Height < 0 ? region.Y + region.Height : region.Y;
        var right = region.Width < 0 ? region.X : region.X + region.Width;
        var bottom = region.Height < 0 ? region.Y : region.Y + region.Height;
        var desktopRight = desktop.X + desktop.Width;
        var desktopBottom = desktop.Y + desktop.Height;
        left = Math.Max(left, desktop.X);
        top = Math.Max(top, desktop.Y);
        right = Math.Min(right, desktopRight);
        bottom = Math.Min(bottom, desktopBottom);
        return new ScreenshotRect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
    }

    public static void Pixelate(
        byte[] pixels,
        int width,
        int height,
        int stride,
        ScreenshotRect region)
    {
        if (region.Width < 1 || region.Height < 1)
            return;

        var left = Math.Max(0, region.X);
        var top = Math.Max(0, region.Y);
        var right = Math.Min(width, region.X + region.Width);
        var bottom = Math.Min(height, region.Y + region.Height);
        if (right <= left || bottom <= top)
            return;

        for (var blockY = top; blockY < bottom; blockY += 8)
        {
            for (var blockX = left; blockX < right; blockX += 8)
            {
                var blockRight = Math.Min(blockX + 8, right);
                var blockBottom = Math.Min(blockY + 8, bottom);
                long b = 0, g = 0, r = 0, a = 0;
                var count = 0;
                for (var y = blockY; y < blockBottom; y++)
                {
                    for (var x = blockX; x < blockRight; x++)
                    {
                        var i = y * stride + x * 4;
                        b += pixels[i];
                        g += pixels[i + 1];
                        r += pixels[i + 2];
                        a += pixels[i + 3];
                        count++;
                    }
                }

                var avgB = (byte)(b / count);
                var avgG = (byte)(g / count);
                var avgR = (byte)(r / count);
                var avgA = (byte)(a / count);
                for (var y = blockY; y < blockBottom; y++)
                {
                    for (var x = blockX; x < blockRight; x++)
                    {
                        var i = y * stride + x * 4;
                        pixels[i] = avgB;
                        pixels[i + 1] = avgG;
                        pixels[i + 2] = avgR;
                        pixels[i + 3] = avgA;
                    }
                }
            }
        }
    }

    public static string FileName(DateTime localTime, IReadOnlyCollection<string> existingNames)
    {
        var stamp = localTime.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var first = "Screenshot-" + stamp + ".png";
        if (!ContainsName(existingNames, first))
            return first;

        for (var n = 2; ; n++)
        {
            var candidate = "Screenshot-" + stamp + "-" + n.ToString(CultureInfo.InvariantCulture) + ".png";
            if (!ContainsName(existingNames, candidate))
                return candidate;
        }
    }

    public static IReadOnlyList<ScreenshotMark> Undo(IReadOnlyList<ScreenshotMark> marks)
    {
        if (marks.Count == 0)
            return marks;
        var kept = new ScreenshotMark[marks.Count - 1];
        for (var i = 0; i < kept.Length; i++)
            kept[i] = marks[i];
        return kept;
    }

    private static bool ContainsName(IReadOnlyCollection<string> existingNames, string name)
    {
        foreach (var existing in existingNames)
        {
            if (existing.Equals(name, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
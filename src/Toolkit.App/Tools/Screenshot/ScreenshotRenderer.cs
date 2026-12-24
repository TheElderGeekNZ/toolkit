using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Toolkit.Core;

namespace Toolkit.App.Tools.Screenshot;

public static class ScreenshotRenderer
{
    public static BitmapSource ToBitmap(CapturedImage image, IReadOnlyList<ScreenshotMark> marks)
    {
        var pixels = (byte[])image.Pixels.Clone();
        var appliedThrough = 0;
        for (var i = 0; i < marks.Count; i++)
        {
            var mark = marks[i];
            if (mark.Kind != "Pixelate" || mark.Points.Count < 2)
                continue;

            if (i > appliedThrough)
                pixels = BakeMarks(image.Width, image.Height, pixels, marks, appliedThrough, i);

            var region = ScreenshotService.ClampRegion(
                RegionOf(mark),
                new ScreenshotRect(0, 0, image.Width, image.Height));
            if (region.Width >= 1 && region.Height >= 1)
            {
                ScreenshotService.Pixelate(
                    pixels,
                    image.Width,
                    image.Height,
                    image.Width * 4,
                    region);
            }

            appliedThrough = i + 1;
        }

        return RenderMarks(image.Width, image.Height, pixels, marks, appliedThrough, marks.Count);
    }

    public static ScreenshotRect RegionOf(ScreenshotMark mark)
    {
        var a = mark.Points[0];
        var b = mark.Points[1];
        return new ScreenshotRect(a.X, a.Y, b.X - a.X, b.Y - a.Y);
    }

    private static byte[] BakeMarks(
        int width,
        int height,
        byte[] pixels,
        IReadOnlyList<ScreenshotMark> marks,
        int start,
        int end)
    {
        var rendered = RenderMarks(width, height, pixels, marks, start, end);
        var converted = new FormatConvertedBitmap(rendered, PixelFormats.Bgra32, null, 0);
        var stride = width * 4;
        var baked = new byte[stride * height];
        converted.CopyPixels(baked, stride, 0);
        return baked;
    }

    private static BitmapSource RenderMarks(
        int width,
        int height,
        byte[] pixels,
        IReadOnlyList<ScreenshotMark> marks,
        int start,
        int end)
    {
        var bitmap = BitmapSource.Create(
            width,
            height,
            96,
            96,
            PixelFormats.Bgra32,
            null,
            pixels,
            width * 4);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawImage(bitmap, new Rect(0, 0, width, height));
            for (var i = start; i < end; i++)
                Draw(dc, marks[i]);
        }

        var rendered = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        rendered.Render(visual);
        rendered.Freeze();
        return rendered;
    }

    private static void Draw(DrawingContext dc, ScreenshotMark mark)
    {
        if (mark.Kind == "Pixelate" || mark.Points.Count == 0)
            return;
        var color = ToColor(mark.Color);
        if (mark.Kind == "Highlight" && mark.Points.Count >= 2)
        {
            var region = ScreenshotService.ClampRegion(
                RegionOf(mark),
                new ScreenshotRect(0, 0, int.MaxValue / 4, int.MaxValue / 4));
            dc.DrawRectangle(
                new SolidColorBrush(Color.FromArgb(102, color.R, color.G, color.B)),
                null,
                new Rect(region.X, region.Y, region.Width, region.Height));
            return;
        }

        var pen = new Pen(new SolidColorBrush(color), mark.Thickness);
        if (mark.Kind == "Pen")
        {
            for (var i = 1; i < mark.Points.Count; i++)
            {
                dc.DrawLine(
                    pen,
                    new Point(mark.Points[i - 1].X, mark.Points[i - 1].Y),
                    new Point(mark.Points[i].X, mark.Points[i].Y));
            }

            return;
        }

        if (mark.Kind == "Text")
        {
            var text = new FormattedText(
                mark.Text,
                System.Globalization.CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                new Typeface("Segoe UI"),
                16 + mark.Thickness,
                new SolidColorBrush(color),
                1.25);
            dc.DrawText(text, new Point(mark.Points[0].X, mark.Points[0].Y));
            return;
        }

        if (mark.Points.Count < 2)
            return;
        var start = new Point(mark.Points[0].X, mark.Points[0].Y);
        var end = new Point(mark.Points[1].X, mark.Points[1].Y);
        if (mark.Kind == "Rectangle")
        {
            var region = ScreenshotService.ClampRegion(
                RegionOf(mark),
                new ScreenshotRect(0, 0, int.MaxValue / 4, int.MaxValue / 4));
            dc.DrawRectangle(null, pen, new Rect(region.X, region.Y, region.Width, region.Height));
            return;
        }

        dc.DrawLine(pen, start, end);
        var angle = Math.Atan2(end.Y - start.Y, end.X - start.X);
        var head = 8 + mark.Thickness;
        var left = new Point(
            end.X - head * Math.Cos(angle - Math.PI / 6),
            end.Y - head * Math.Sin(angle - Math.PI / 6));
        var right = new Point(
            end.X - head * Math.Cos(angle + Math.PI / 6),
            end.Y - head * Math.Sin(angle + Math.PI / 6));
        dc.DrawLine(pen, end, left);
        dc.DrawLine(pen, end, right);
    }

    private static Color ToColor(string name) => name switch
    {
        "Orange" => Color.FromRgb(255, 140, 0),
        "Yellow" => Color.FromRgb(255, 215, 0),
        "Green" => Color.FromRgb(0, 160, 0),
        "Blue" => Color.FromRgb(0, 102, 255),
        "Black" => Color.FromRgb(0, 0, 0),
        _ => Color.FromRgb(255, 0, 0)
    };
}

using System.Globalization;
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class ScreenshotServiceTests
{
    [Fact]
    public void Parse_color_accepts_the_six_names_and_rejects_others()
    {
        var red = ScreenshotService.ParseColor(" red ");
        var black = ScreenshotService.ParseColor("BLACK");
        var bad = ScreenshotService.ParseColor("Purple");

        Assert.True(red.Ok);
        Assert.Equal("Red", red.Value);
        Assert.True(black.Ok);
        Assert.Equal("Black", black.Value);
        Assert.False(bad.Ok);
        Assert.Equal("That markup color is not supported.", bad.Error);
    }

    [Fact]
    public void Parse_thickness_accepts_2_4_and_8()
    {
        Assert.True(ScreenshotService.ParseThickness(2).Ok);
        Assert.Equal(4, ScreenshotService.ParseThickness(4).Value);
        Assert.True(ScreenshotService.ParseThickness(8).Ok);
        var bad = ScreenshotService.ParseThickness(3);
        Assert.False(bad.Ok);
        Assert.Equal("That markup thickness is not supported.", bad.Error);
    }

    [Fact]
    public void Clamp_region_normalizes_a_reverse_drag_and_clips_to_the_desktop()
    {
        var desktop = new ScreenshotRect(0, 0, 100, 80);
        var reverse = ScreenshotService.ClampRegion(new ScreenshotRect(40, 30, -20, -10), desktop);
        var clipped = ScreenshotService.ClampRegion(new ScreenshotRect(-5, 70, 20, 20), desktop);

        Assert.Equal(new ScreenshotRect(20, 20, 20, 10), reverse);
        Assert.Equal(new ScreenshotRect(0, 70, 15, 10), clipped);
    }

    [Fact]
    public void Pixelate_averages_an_eight_by_eight_block_and_leaves_outside_pixels()
    {
        const int width = 10;
        const int height = 10;
        const int stride = width * 4;
        var pixels = new byte[stride * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var i = y * stride + x * 4;
                pixels[i] = (byte)(x < 8 && y < 8 ? 0 : 255);
                pixels[i + 1] = (byte)(x < 8 && y < 8 ? 0 : 255);
                pixels[i + 2] = (byte)(x < 8 && y < 8 ? (x < 4 ? 0 : 100) : 255);
                pixels[i + 3] = 255;
            }
        }

        ScreenshotService.Pixelate(pixels, width, height, stride, new ScreenshotRect(0, 0, 8, 8));

        Assert.Equal(50, pixels[2]);
        Assert.Equal(50, pixels[4 * 4 + 2]);
        Assert.Equal(255, pixels[8 * 4 + 2]);
        Assert.Equal(255, pixels[9 * stride + 2]);
    }

    [Fact]
    public void File_name_uses_the_timestamp_and_adds_a_suffix_when_needed()
    {
        var time = new DateTime(2026, 12, 24, 15, 4, 5);
        var first = ScreenshotService.FileName(time, []);
        var second = ScreenshotService.FileName(time, ["Screenshot-20261224-150405.png"]);
        var third = ScreenshotService.FileName(
            time,
            ["screenshot-20261224-150405.png", "Screenshot-20261224-150405-2.png"]);

        Assert.Equal("Screenshot-20261224-150405.png", first);
        Assert.Equal("Screenshot-20261224-150405-2.png", second);
        Assert.Equal("Screenshot-20261224-150405-3.png", third);
    }

    [Fact]
    public void File_name_stays_gregorian_yyyyMMdd_HHmmss_under_invariant_culture()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        var previousUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            var time = new DateTime(2026, 12, 24, 15, 4, 5);
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            Assert.Equal("Screenshot-20261224-150405.png", ScreenshotService.FileName(time, []));
            Assert.Equal(
                "Screenshot-20261224-150405-2.png",
                ScreenshotService.FileName(time, ["Screenshot-20261224-150405.png"]));

            var thai = CultureInfo.GetCultureInfo("th-TH");
            CultureInfo.CurrentCulture = thai;
            CultureInfo.CurrentUICulture = thai;
            Assert.Equal("Screenshot-20261224-150405.png", ScreenshotService.FileName(time, []));
            Assert.Equal(
                "Screenshot-20261224-150405-2.png",
                ScreenshotService.FileName(time, ["Screenshot-20261224-150405.png"]));
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }

    [Fact]
    public void Undo_drops_the_last_mark_and_leaves_an_empty_list_empty()
    {
        var marks = new[]
        {
            new ScreenshotMark("Arrow", "Red", 4, [new ScreenshotPoint(0, 0), new ScreenshotPoint(4, 4)], ""),
            new ScreenshotMark("Rectangle", "Blue", 2, [new ScreenshotPoint(1, 1), new ScreenshotPoint(3, 3)], "")
        };

        var undone = ScreenshotService.Undo(marks);
        var empty = ScreenshotService.Undo([]);

        Assert.Single(undone);
        Assert.Equal("Arrow", undone[0].Kind);
        Assert.Empty(empty);
    }
}
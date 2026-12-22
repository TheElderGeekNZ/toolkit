using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class ColorServiceTests
{
    [Fact]
    public void Short_and_long_hex_parse_to_the_same_color()
    {
        var shortHex = ColorService.Parse("#36c");
        var longHex = ColorService.Parse("#3366CC");

        Assert.True(shortHex.Ok);
        Assert.True(longHex.Ok);
        Assert.Equal("#3366CC", shortHex.Value!.Hex);
        Assert.Equal("#3366CC", longHex.Value!.Hex);
        Assert.Equal("51, 102, 204", longHex.Value.RgbText);
    }

    [Fact]
    public void Rgb_text_parses_to_hex()
    {
        var parsed = ColorService.Parse("51, 102, 204");

        Assert.True(parsed.Ok);
        Assert.Equal("#3366CC", parsed.Value!.Hex);
    }

    [Fact]
    public void Known_rgb_converts_to_hsl_text()
    {
        var color = ColorService.FromRgb(51, 102, 204);

        Assert.Equal("#3366CC", color.Hex);
        Assert.Equal("220, 60%, 50%", color.HslText);
    }

    [Fact]
    public void Hsl_text_parses_to_hex()
    {
        var parsed = ColorService.Parse("220, 60%, 50%");

        Assert.True(parsed.Ok);
        Assert.Equal("#3366CC", parsed.Value!.Hex);
    }

    [Fact]
    public void Invalid_text_fails()
    {
        var parsed = ColorService.Parse("not-a-color");

        Assert.False(parsed.Ok);
        Assert.Equal("The color could not be read.", parsed.Error);
    }

    [Fact]
    public void Hex_with_non_digit_characters_fails()
    {
        var parsed = ColorService.Parse("#33 66C");

        Assert.False(parsed.Ok);
        Assert.Equal("The color could not be read.", parsed.Error);
    }

    [Fact]
    public void Remember_moves_repeats_forward_and_keeps_twenty()
    {
        IReadOnlyList<string> history = [];
        for (var i = 0; i < 20; i++)
            history = ColorService.Remember(history, $"#{i:X2}0000");

        history = ColorService.Remember(history, "#3366CC");
        history = ColorService.Remember(history, "#010000");

        Assert.Equal(20, history.Count);
        Assert.Equal("#010000", history[0]);
        Assert.Equal("#3366CC", history[1]);
        Assert.DoesNotContain("#000000", history);
    }
}
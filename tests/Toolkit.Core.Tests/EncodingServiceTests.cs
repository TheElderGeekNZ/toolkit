using System.Text.RegularExpressions;
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class EncodingServiceTests
{
    private const string Sample = "a b/c";

    [Fact]
    public void Base64_url_and_hex_round_trip()
    {
        Assert.Equal(Sample, EncodingService.Base64Decode(EncodingService.Base64Encode(Sample).Value!).Value);
        Assert.Equal(Sample, EncodingService.UrlDecode(EncodingService.UrlEncode(Sample).Value!).Value);
        Assert.Equal(Sample, EncodingService.HexDecode(EncodingService.HexEncode(Sample).Value!).Value);
    }

    [Fact]
    public void Empty_encode_and_decode_fail()
    {
        Assert.Equal("Enter text to encode.", EncodingService.Base64Encode("").Error);
        Assert.Equal("Enter text to decode.", EncodingService.Base64Decode("").Error);
        Assert.Equal("Enter text to encode.", EncodingService.UrlEncode("").Error);
        Assert.Equal("Enter text to decode.", EncodingService.HexDecode("").Error);
    }

    [Fact]
    public void Bad_base64_and_whitespace_fail()
    {
        Assert.Equal("Base64 input is not valid.", EncodingService.Base64Decode("****").Error);
        Assert.Equal("Base64 input is not valid.", EncodingService.Base64Decode("YQ== ").Error);
    }

    [Fact]
    public void Base64_invalid_utf8_fails()
    {
        Assert.Equal("Base64 input is not valid UTF-8.", EncodingService.Base64Decode("/w==").Error);
    }

    [Fact]
    public void Bad_url_escape_fails()
    {
        Assert.Equal("URL input is not valid.", EncodingService.UrlDecode("%").Error);
    }

    [Fact]
    public void Bad_hex_and_invalid_utf8_fail()
    {
        Assert.Equal("Hex input must be an even number of hex digits.", EncodingService.HexDecode("abc").Error);
        Assert.Equal("Hex input must be an even number of hex digits.", EncodingService.HexDecode("0x61").Error);
        Assert.Equal("Hex input is not valid UTF-8.", EncodingService.HexDecode("ff").Error);
    }

    [Fact]
    public void NewGuid_is_lowercase_version_4()
    {
        var first = GuidService.NewGuid();
        var second = GuidService.NewGuid();

        Assert.Matches(
            new Regex("^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$"),
            first);
        Assert.NotEqual(first, second);
    }
}

using System.Text;

namespace Toolkit.Core;

public static class EncodingService
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static CoreResult<string> Base64Encode(string text)
    {
        if (string.IsNullOrEmpty(text))
            return CoreResult<string>.Fail("Enter text to encode.");
        return CoreResult<string>.Success(Convert.ToBase64String(Utf8.GetBytes(text)));
    }

    public static CoreResult<string> Base64Decode(string text)
    {
        if (string.IsNullOrEmpty(text))
            return CoreResult<string>.Fail("Enter text to decode.");
        if (text.Any(char.IsWhiteSpace))
            return CoreResult<string>.Fail("Base64 input is not valid.");
        try
        {
            var bytes = Convert.FromBase64String(text);
            return CoreResult<string>.Success(Utf8.GetString(bytes));
        }
        catch (FormatException)
        {
            return CoreResult<string>.Fail("Base64 input is not valid.");
        }
        catch (DecoderFallbackException)
        {
            return CoreResult<string>.Fail("Base64 input is not valid UTF-8.");
        }
    }

    public static CoreResult<string> UrlEncode(string text)
    {
        if (string.IsNullOrEmpty(text))
            return CoreResult<string>.Fail("Enter text to encode.");
        return CoreResult<string>.Success(Uri.EscapeDataString(text));
    }

    public static CoreResult<string> UrlDecode(string text)
    {
        if (string.IsNullOrEmpty(text))
            return CoreResult<string>.Fail("Enter text to decode.");
        if (!HasValidPercentEscapes(text))
            return CoreResult<string>.Fail("URL input is not valid.");
        try
        {
            return CoreResult<string>.Success(Uri.UnescapeDataString(text));
        }
        catch (UriFormatException)
        {
            return CoreResult<string>.Fail("URL input is not valid.");
        }
    }

    private static bool HasValidPercentEscapes(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '%')
                continue;
            if (i + 2 >= text.Length || !Uri.IsHexDigit(text[i + 1]) || !Uri.IsHexDigit(text[i + 2]))
                return false;
            i += 2;
        }

        return true;
    }

    public static CoreResult<string> HexEncode(string text)
    {
        if (string.IsNullOrEmpty(text))
            return CoreResult<string>.Fail("Enter text to encode.");
        return CoreResult<string>.Success(Convert.ToHexString(Utf8.GetBytes(text)).ToLowerInvariant());
    }

    public static CoreResult<string> HexDecode(string text)
    {
        if (string.IsNullOrEmpty(text))
            return CoreResult<string>.Fail("Enter text to decode.");
        if (text.Length % 2 != 0 || text.Any(ch => !Uri.IsHexDigit(ch)))
            return CoreResult<string>.Fail("Hex input must be an even number of hex digits.");
        try
        {
            var bytes = Convert.FromHexString(text);
            return CoreResult<string>.Success(Utf8.GetString(bytes));
        }
        catch (DecoderFallbackException)
        {
            return CoreResult<string>.Fail("Hex input is not valid UTF-8.");
        }
    }
}

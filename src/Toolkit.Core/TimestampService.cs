using System.Globalization;
using System.Text.RegularExpressions;

namespace Toolkit.Core;

public static class TimestampService
{
    private const string EmptyMessage = "Enter a timestamp.";
    private const string UnrecognizedMessage = "Enter Unix seconds, Unix milliseconds, or an ISO-8601 timestamp.";
    private const string RangeMessage = "That timestamp is outside the supported range.";

    public static CoreResult<TimestampSet> Convert(string input)
    {
        var text = input.Trim();
        if (text.Length == 0)
            return CoreResult<TimestampSet>.Fail(EmptyMessage);

        if (TryDigits(text, out var negative, out var digits))
        {
            if (digits.Length is < 1 or > 10 && digits.Length != 13)
                return CoreResult<TimestampSet>.Fail(UnrecognizedMessage);
            if (!long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var magnitude))
                return CoreResult<TimestampSet>.Fail(RangeMessage);
            var value = negative ? -magnitude : magnitude;
            try
            {
                var instant = digits.Length == 13
                    ? DateTimeOffset.FromUnixTimeMilliseconds(value)
                    : DateTimeOffset.FromUnixTimeSeconds(value);
                return CoreResult<TimestampSet>.Success(Format(instant));
            }
            catch (ArgumentOutOfRangeException)
            {
                return CoreResult<TimestampSet>.Fail(RangeMessage);
            }
        }

        if (!TryIso(text, out var parsed))
            return CoreResult<TimestampSet>.Fail(UnrecognizedMessage);
        return CoreResult<TimestampSet>.Success(Format(parsed));
    }

    public static TimestampSet Now() => Format(DateTimeOffset.UtcNow);

    private static bool TryDigits(string text, out bool negative, out string digits)
    {
        negative = false;
        digits = text;
        if (text.StartsWith('-'))
        {
            negative = true;
            digits = text[1..];
        }

        if (digits.Length == 0 || digits.Any(ch => ch is < '0' or > '9'))
        {
            digits = "";
            return false;
        }

        return true;
    }

    private static bool TryIso(string text, out DateTimeOffset instant)
    {
        if (HasZone(text))
        {
            return DateTimeOffset.TryParse(
                text,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out instant);
        }

        if (!DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date))
        {
            instant = default;
            return false;
        }

        instant = new DateTimeOffset(DateTime.SpecifyKind(date, DateTimeKind.Unspecified), TimeSpan.Zero);
        return true;
    }

    private static bool HasZone(string text) =>
        text.EndsWith('Z') || text.EndsWith('z')
        || Regex.IsMatch(text, @"(?:T|\s)\d{2}:\d{2}(?::\d{2})?(?:\.\d+)?[+-]\d{2}(?::?\d{2})?$");

    private static TimestampSet Format(DateTimeOffset instant)
    {
        var utc = instant.ToUniversalTime();
        var local = TimeZoneInfo.ConvertTime(instant, TimeZoneInfo.Local);
        return new TimestampSet(
            utc.ToUnixTimeSeconds(),
            utc.ToUnixTimeMilliseconds(),
            utc.ToString("yyyy-MM-ddTHH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture),
            local.ToString("yyyy-MM-ddTHH:mm:ss.fffffffzzz", CultureInfo.InvariantCulture));
    }
}

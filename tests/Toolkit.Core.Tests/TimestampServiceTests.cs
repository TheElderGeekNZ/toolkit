using System.Globalization;
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class TimestampServiceTests
{
    private const string Instant = "2023-11-14T22:13:20.0000000Z";

    [Theory]
    [InlineData("1700000000")]
    [InlineData("1700000000000")]
    [InlineData("2023-11-14T22:13:20Z")]
    [InlineData("2023-11-14T22:13:20")]
    [InlineData("2023-11-14T17:13:20-05:00")]
    public void Known_inputs_share_one_instant(string input)
    {
        var result = TimestampService.Convert(input);

        Assert.True(result.Ok);
        Assert.Equal(1700000000L, result.Value!.UnixSeconds);
        Assert.Equal(1700000000000L, result.Value.UnixMilliseconds);
        Assert.Equal(Instant, result.Value.IsoUtc);
        Assert.Equal(LocalText(Instant), result.Value.IsoLocal);
    }

    [Fact]
    public void Negative_one_second_is_before_the_epoch()
    {
        var result = TimestampService.Convert("-1");

        Assert.True(result.Ok);
        Assert.Equal(-1L, result.Value!.UnixSeconds);
        Assert.Equal(-1000L, result.Value.UnixMilliseconds);
        Assert.Equal("1969-12-31T23:59:59.0000000Z", result.Value.IsoUtc);
    }

    [Fact]
    public void Fractional_iso_truncates_unix_fields_toward_zero()
    {
        var result = TimestampService.Convert("2023-11-14T22:13:20.1234567Z");

        Assert.True(result.Ok);
        Assert.Equal(1700000000L, result.Value!.UnixSeconds);
        Assert.Equal(1700000000123L, result.Value.UnixMilliseconds);
        Assert.Equal("2023-11-14T22:13:20.1234567Z", result.Value.IsoUtc);
    }

    [Fact]
    public void Leading_zeros_count_and_keep_the_numeric_value()
    {
        var result = TimestampService.Convert("0000000001");

        Assert.True(result.Ok);
        Assert.Equal(1L, result.Value!.UnixSeconds);
        Assert.Equal(1000L, result.Value.UnixMilliseconds);
        Assert.Equal("1970-01-01T00:00:01.0000000Z", result.Value.IsoUtc);
    }

    [Fact]
    public void Zero_is_the_epoch()
    {
        var result = TimestampService.Convert("0");

        Assert.True(result.Ok);
        Assert.Equal(0L, result.Value!.UnixSeconds);
        Assert.Equal(0L, result.Value.UnixMilliseconds);
        Assert.Equal("1970-01-01T00:00:00.0000000Z", result.Value.IsoUtc);
    }

    [Fact]
    public void Date_only_is_midnight_utc()
    {
        var result = TimestampService.Convert("2023-11-14");

        Assert.True(result.Ok);
        Assert.Equal("2023-11-14T00:00:00.0000000Z", result.Value!.IsoUtc);
    }

    [Fact]
    public void Negative_milliseconds_keep_the_sign()
    {
        var result = TimestampService.Convert("-1700000000000");

        Assert.True(result.Ok);
        Assert.Equal(-1700000000L, result.Value!.UnixSeconds);
        Assert.Equal(-1700000000000L, result.Value.UnixMilliseconds);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_input_asks_for_a_timestamp(string input)
    {
        var result = TimestampService.Convert(input);

        Assert.False(result.Ok);
        Assert.Equal("Enter a timestamp.", result.Error);
    }

    [Theory]
    [InlineData("-")]
    [InlineData("abc")]
    [InlineData("+1700000000")]
    [InlineData("17000000000")]
    [InlineData("170000000000")]
    [InlineData("17000000000000")]
    [InlineData("253402300800")]
    public void Unrecognized_input_uses_the_format_message(string input)
    {
        var result = TimestampService.Convert(input);

        Assert.False(result.Ok);
        Assert.Equal("Enter Unix seconds, Unix milliseconds, or an ISO-8601 timestamp.", result.Error);
    }

    [Fact]
    public void Now_is_within_one_second_of_utc_now()
    {
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);
        var set = TimestampService.Now();
        var after = DateTimeOffset.UtcNow.AddSeconds(1);
        var instant = DateTimeOffset.Parse(set.IsoUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

        Assert.InRange(instant, before, after);
        Assert.Equal(instant.ToUnixTimeSeconds(), set.UnixSeconds);
        Assert.Equal(instant.ToUnixTimeMilliseconds(), set.UnixMilliseconds);
        Assert.Equal(LocalText(set.IsoUtc), set.IsoLocal);
    }

    private static string LocalText(string utc)
    {
        var instant = DateTimeOffset.Parse(utc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        var local = TimeZoneInfo.ConvertTime(instant, TimeZoneInfo.Local);
        return local.ToString("yyyy-MM-ddTHH:mm:ss.fffffffzzz", CultureInfo.InvariantCulture);
    }
}

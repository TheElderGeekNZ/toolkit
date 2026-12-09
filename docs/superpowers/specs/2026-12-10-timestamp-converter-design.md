# Timestamp converter

Date: 2026-12-10
Status: Draft

## Purpose

Add one tool for reading timestamps copied from logs and APIs. The user pastes a value and sees the same instant as Unix seconds, Unix milliseconds, ISO-8601 UTC, and ISO-8601 local time.

This is F030 from the research summary. The first slice left it out.

## Decisions

- The tool joins the existing WPF shell. `Toolkit.Core` owns the conversion. `Toolkit.App` owns the view.
- One paste box detects the input. There is no kind dropdown and there are no linked edit fields.
- A successful conversion saves `lastTimestamp` and restores that text on the next visit. Results stay empty until the user runs Convert.
- No new packages. The assembly version stays `0.1.0`.

## Scope

In:

- Sidebar entry `timestamp` / Timestamp Converter, after Subnet Calculator.
- Unix seconds, Unix milliseconds, and ISO-8601 input.
- Four results: Unix seconds, Unix milliseconds, ISO-8601 UTC, and ISO-8601 local.
- Convert, Now, Copy, and Enter.

Out:

- Windows FILETIME, .NET ticks, and custom format strings.
- Time zones other than UTC and the current local offset.
- A history list.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public sealed record TimestampSet(
    long UnixSeconds,
    long UnixMilliseconds,
    string IsoUtc,
    string IsoLocal);

public static class TimestampService
{
    public static CoreResult<TimestampSet> Convert(string input);
    public static TimestampSet Now();
}
```

`Convert` reports expected failures as `CoreResult` values. `Now` uses `DateTimeOffset.UtcNow` and returns a set. The view does not format dates.

`Toolkit.App` adds `TimestampToolModule`, `TimestampViewModel`, and `TimestampView`. The module id is `timestamp` and the title is `Timestamp Converter`. The view model uses `INotifyPropertyChanged` and `RelayCommand`. The view has one input, Convert, Now, four read-only result rows, a Copy button on each row, and the existing one-line status area.

`SettingsDocument` gains `lastTimestamp`, default `""`. JSON uses the existing camelCase options, so the property is `lastTimestamp`. A null stored value loads as `""`.

Sidebar order:

| Order | Title | Id |
| --- | --- | --- |
| 1 | Hash & Encoding | `hash-encoding` |
| 2 | Formatter | `formatter` |
| 3 | Subnet Calculator | `subnet` |
| 4 | Timestamp Converter | `timestamp` |

## Data flow

Convert trims the input. The trimmed text is the value that can be saved.

Numeric input is an optional leading `-` followed only by digits. The minus sign does not count toward the length. Leading zeros count toward the length and do not change the numeric value. A leading `+`, or a lone `-`, is not numeric.

- 1 to 10 digits: Unix seconds.
- 13 digits: Unix milliseconds.
- Any other digit length fails.

Every other value is ISO-8601, parsed with the invariant culture.

- `Z` or a numeric offset is honored.
- A missing offset is UTC. The service does not let `DateTimeOffset.TryParse` assume the local zone.
- A date with no time is midnight. `2023-11-14` is `2023-11-14T00:00:00.0000000Z`.

The instant is kept at `DateTimeOffset` precision. Unix seconds and Unix milliseconds truncate toward zero. They do not round.

UTC text is `yyyy-MM-ddTHH:mm:ss.fffffffZ`.
Local text is `yyyy-MM-ddTHH:mm:ss.fffffffzzz`, using the offset of the current local zone for that instant.

`Now` builds the set for `DateTimeOffset.UtcNow`, writes the UTC text into the input, and shows the four fields.

A success saves the text that is in the input after the action. Convert saves the trimmed pasted text. Now saves the UTC text it just wrote. The next visit restores `lastTimestamp` into the input and leaves the four results empty.

Enter in the input runs Convert.

These inputs are one instant, Unix seconds `1700000000` and Unix milliseconds `1700000000000`:

- `1700000000`
- `1700000000000`
- `2023-11-14T22:13:20Z`
- `2023-11-14T22:13:20`
- `2023-11-14T17:13:20-05:00`

Their UTC text is `2023-11-14T22:13:20.0000000Z`.

`-1` is Unix seconds for `1969-12-31T23:59:59.0000000Z`, and its Unix milliseconds value is `-1000`.

`2023-11-14T22:13:20.1234567Z` keeps those seven digits in the UTC text. Its Unix seconds value is `1700000000`. Its Unix milliseconds value is `1700000000123`.

## Error handling

Expected failures do not throw.

| Condition | Status |
| --- | --- |
| Empty or whitespace | `Enter a timestamp.` |
| Digit length other than 1–10 or 13, or text that is not ISO-8601 | `Enter Unix seconds, Unix milliseconds, or an ISO-8601 timestamp.` |
| Instant outside `DateTimeOffset` year 1 through 9999 | `That timestamp is outside the supported range.` |

Digit length is decided before the range. A 1–10 digit value is seconds, and a 13-digit value is milliseconds. `FromUnixTimeSeconds` or `FromUnixTimeMilliseconds` throws for an instant outside year 1 through 9999, and that throw becomes the range message. `253402300800` has 12 digits, so it uses the unrecognized message.

A failure sets the status to that text and leaves the previous results and `lastTimestamp` unchanged.

Copy writes that row with `Clipboard.SetText`. Success shows `Copied.` A clipboard failure shows `Could not copy.` Copy of an empty row leaves the status unchanged.

A successful Convert or Now shows `Converted.` when the settings save returns true, and `Settings could not be saved.` when it returns false.

`RelayCommand` puts any other exception message on the status line.

## Testing

`tests/Toolkit.Core.Tests/TimestampServiceTests.cs` covers `TimestampService`. There is no app test project.

- `1700000000`, `1700000000000`, `2023-11-14T22:13:20Z`, `2023-11-14T22:13:20`, and `2023-11-14T17:13:20-05:00` share Unix seconds `1700000000`, Unix milliseconds `1700000000000`, and UTC text `2023-11-14T22:13:20.0000000Z`.
- `-1` is Unix seconds `-1`, Unix milliseconds `-1000`, and UTC text `1969-12-31T23:59:59.0000000Z`.
- `2023-11-14T22:13:20.1234567Z` truncates to Unix seconds `1700000000` and Unix milliseconds `1700000000123`, and the UTC text keeps `.1234567Z`.
- The local text for a fixed instant equals that instant formatted with `TimeZoneInfo.Local`.
- `Now` is within one second of `DateTimeOffset.UtcNow`, and its four fields describe that same instant.
- `""` and `"   "` fail with `Enter a timestamp.`
- `"-"`, `"abc"`, `"+1700000000"`, an 11-digit number, a 12-digit number, and a 14-digit number fail with `Enter Unix seconds, Unix milliseconds, or an ISO-8601 timestamp.`
- `0` is Unix seconds `0` and UTC text `1970-01-01T00:00:00.0000000Z`.
- `2023-11-14` is midnight UTC, `2023-11-14T00:00:00.0000000Z`.
- `253402300800` has 12 digits, so it fails with `Enter Unix seconds, Unix milliseconds, or an ISO-8601 timestamp.`

The view is checked by hand: paste `1700000000`, press Enter, run Now, copy the UTC row, close, launch again, and confirm the input restored while the results start empty.

## Done when

- `dotnet test` passes.
- The manual view check above passes.

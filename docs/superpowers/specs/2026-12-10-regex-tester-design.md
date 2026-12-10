# Regex tester

Date: 2026-12-10
Status: Draft

## Purpose

Add one tool for trying a regular expression against text without leaving the toolkit. The user types a pattern and a subject and sees the matches colored in the subject, with each match and its capture groups listed.

This is F012 from the backlog. The first version is live match only.

## Decisions

- The tool joins the existing WPF shell. `Toolkit.Core` owns the match. `Toolkit.App` owns the view.
- The subject is an AvalonEdit document. Match spans are colored there. AvalonEdit is already referenced by the app. There is no new package.
- The view model does not reference AvalonEdit.
- A pattern library and replace stay out.
- The assembly version stays `0.1.0`.

## Scope

In:

- Sidebar entry `regex` / Regex Tester, after Timestamp Converter.
- One pattern, one subject, and three flags: Ignore case, Multiline, and Singleline.
- Colored non-empty match spans, and a list of matches and capture groups.
- A one-second match timeout.

Out:

- A saved pattern library.
- Replace.
- Regex options other than CultureInvariant, IgnoreCase, Multiline, and Singleline.
- Saving the subject text.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public sealed record RegexGroup(string Name, string Value, int Index, int Length);

public sealed record RegexMatch(int Index, int Length, string Value, IReadOnlyList<RegexGroup> Groups);

public sealed record RegexTest(IReadOnlyList<RegexMatch> Matches);

public static class RegexService
{
    public static CoreResult<RegexTest> Test(string pattern, string text, bool ignoreCase, bool multiline, bool singleline);
}
```

Group 0 is omitted. A named group keeps its name. A numbered group uses its number as the name, such as `1`.

`Toolkit.App` adds `RegexToolModule`, `RegexViewModel`, and `RegexView`. The module id is `regex` and the title is `Regex Tester`. The view has a pattern box, the three checkboxes, an AvalonEdit subject, a match list, and the existing one-line status area. There is no Convert button.

`SettingsDocument` gains:

- `LastRegexPattern`, default `""`. JSON name `lastRegexPattern`. A null loads as `""`.
- `RegexIgnoreCase`, `RegexMultiline`, and `RegexSingleline`, each default `false`.

Sidebar order:

| Order | Title | Id |
| --- | --- | --- |
| 1 | Hash & Encoding | `hash-encoding` |
| 2 | Formatter | `formatter` |
| 3 | Subnet Calculator | `subnet` |
| 4 | Timestamp Converter | `timestamp` |
| 5 | Regex Tester | `regex` |

## Data flow

Every change to the pattern, the subject, or a flag runs `RegexService.Test` immediately.

The pattern is trimmed. The subject is not trimmed.

The service always includes `RegexOptions.CultureInvariant`. It adds `IgnoreCase`, `Multiline`, or `Singleline` only when that flag is true. It does not use `Compiled`. The match timeout is one second.

`Regex.Matches` supplies the matches. Those matches do not overlap. A zero-length match is included in the list and is not colored. Every other match span gets a yellow background in the subject. The rest of the text keeps the default colors.

An empty pattern does not construct a `Regex`.

A success with matches shows `1 match.` or `N matches.` A success with none shows `No matches.` A success saves `lastRegexPattern` and the three flags. A failure does not save. The subject is never saved.

The next visit restores the pattern and the three flags. The subject starts empty, and the list and highlights start empty.

## Error handling

Expected failures do not throw.

| Condition | Status |
| --- | --- |
| Empty or whitespace pattern | `Enter a pattern.` |
| Pattern the .NET parser rejects | The `RegexParseException` message |
| Match longer than one second | `Regex match timed out.` |
| Valid pattern, no matches | `No matches.` |

`(` fails with `parsing "(" - Not enough )'s.`

A failure clears the match list and the highlights. A success that cannot be saved shows `Settings could not be saved.`

The view catches a coloring failure, leaves the subject uncolored, and keeps the window open. Any other exception is the status text.

## Testing

`tests/Toolkit.Core.Tests/RegexServiceTests.cs` covers `RegexService`. There is no app test project.

- `(\w+)` against `ab cd` returns two matches. The first is index 0, length 2, value `ab`, with group `1` equal to `ab`. The second is index 3, length 2, value `cd`, with group `1` equal to `cd`.
- `(?<word>\w+)` against `ab` returns one match whose only group is named `word`, value `ab`, index 0, length 2.
- `ab` against `AB` has no match when Ignore case is false, and one match of value `AB` when it is true.
- `^b` against `a` plus a newline plus `b` has no match when Multiline is false, and one match at index 2 when it is true.
- `a.b` against `a` plus a newline plus `b` has no match when Singleline is false, and one match when it is true.
- `(?=a)` against `a` returns one match at index 0 with length 0 and value `""`.
- `z` against `ab` succeeds with no matches.
- `""` and `"   "` fail with `Enter a pattern.`
- `(` fails with `parsing "(" - Not enough )'s.`
- `(a+)+$` against 28 `a` characters followed by `!` fails with `Regex match timed out.`

The view is checked by hand: type `(\w+)` and subject `ab cd`, confirm two yellow spans and group `1` on each match, turn on Ignore case, close, launch again, and confirm the pattern and Ignore case are restored while the subject, list, and highlights start empty.

## Done when

- `dotnet test` passes.
- The manual view check above passes.

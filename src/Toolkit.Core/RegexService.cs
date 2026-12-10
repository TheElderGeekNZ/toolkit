using System.Text.RegularExpressions;

namespace Toolkit.Core;

public static class RegexService
{
    public static CoreResult<RegexTest> Test(string pattern, string text, bool ignoreCase, bool multiline, bool singleline)
    {
        var trimmed = pattern.Trim();
        if (trimmed.Length == 0)
            return CoreResult<RegexTest>.Fail("Enter a pattern.");

        var options = RegexOptions.CultureInvariant;
        if (ignoreCase)
            options |= RegexOptions.IgnoreCase;
        if (multiline)
            options |= RegexOptions.Multiline;
        if (singleline)
            options |= RegexOptions.Singleline;

        try
        {
            var regex = new Regex(trimmed, options, TimeSpan.FromSeconds(1));
            var matches = new List<RegexMatch>();
            foreach (Match match in regex.Matches(text))
            {
                var groups = new List<RegexGroup>();
                for (var i = 1; i < match.Groups.Count; i++)
                {
                    var group = match.Groups[i];
                    if (!group.Success)
                        continue;
                    groups.Add(new RegexGroup(regex.GroupNameFromNumber(i), group.Value, group.Index, group.Length));
                }

                matches.Add(new RegexMatch(match.Index, match.Length, match.Value, groups));
            }

            return CoreResult<RegexTest>.Success(new RegexTest(matches));
        }
        catch (RegexParseException ex)
        {
            return CoreResult<RegexTest>.Fail(ex.Message);
        }
        catch (RegexMatchTimeoutException)
        {
            return CoreResult<RegexTest>.Fail("Regex match timed out.");
        }
    }
}

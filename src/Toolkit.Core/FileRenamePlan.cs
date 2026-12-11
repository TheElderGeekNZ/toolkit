using System.Globalization;

namespace Toolkit.Core;

public sealed record RenameRow(string Current, string Proposed);

public static class FileRenamePlan
{
    public static CoreResult<IReadOnlyList<RenameRow>> Preview(
        IReadOnlyList<string> fileNames,
        string prefix,
        string suffix,
        string number,
        IReadOnlyList<string> occupiedNames)
    {
        int? start = null;
        var width = 0;
        if (!string.IsNullOrWhiteSpace(number))
        {
            if (number.Any(ch => !char.IsDigit(ch))
                || !int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
                return CoreResult<IReadOnlyList<RenameRow>>.Fail("Enter a starting number.");
            start = parsed;
            width = number.Length;
        }

        var ordered = fileNames
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(name => name, StringComparer.Ordinal)
            .ToList();
        var rows = new List<RenameRow>();
        for (var index = 0; index < ordered.Count; index++)
        {
            var digits = "";
            if (start is int value)
            {
                var next = (long)value + index;
                if (next > int.MaxValue)
                    return CoreResult<IReadOnlyList<RenameRow>>.Fail("Enter a starting number.");
                digits = ((int)next).ToString(CultureInfo.InvariantCulture).PadLeft(width, '0');
            }

            var current = ordered[index];
            var (stem, extension) = Split(current);
            var proposed = prefix + digits + (digits.Length > 0 ? "-" : "") + stem + suffix + extension;
            if (IsInvalid(proposed))
                return CoreResult<IReadOnlyList<RenameRow>>.Fail($"The name '{proposed}' is not valid.");

            var earlier = rows.FirstOrDefault(row => string.Equals(row.Proposed, proposed, StringComparison.OrdinalIgnoreCase));
            if (earlier is not null)
                return CoreResult<IReadOnlyList<RenameRow>>.Fail($"Two files would have the name '{earlier.Proposed}'.");
            if (!string.Equals(current, proposed, StringComparison.OrdinalIgnoreCase)
                && occupiedNames.Any(name => string.Equals(name, proposed, StringComparison.OrdinalIgnoreCase)))
                return CoreResult<IReadOnlyList<RenameRow>>.Fail($"The name '{proposed}' already exists.");

            rows.Add(new RenameRow(current, proposed));
        }

        return CoreResult<IReadOnlyList<RenameRow>>.Success(rows);
    }

    private static (string Stem, string Extension) Split(string name)
    {
        if (name.StartsWith('.') && name.IndexOf('.', 1) < 0)
            return (name, "");
        var dot = name.LastIndexOf('.');
        if (dot <= 0)
            return (name, "");
        return (name[..dot], name[dot..]);
    }

    private static bool IsInvalid(string proposed)
    {
        if (proposed.Length == 0 || proposed is "." or "..")
            return true;
        if (proposed[^1] is ' ' or '.')
            return true;
        if (proposed.Any(ch => ch < ' ' || ch is '\\' or '/' or ':' or '*' or '?' or '"' or '<' or '>' or '|'))
            return true;
        var stem = Split(proposed).Stem;
        if (stem.Equals("CON", StringComparison.OrdinalIgnoreCase)
            || stem.Equals("PRN", StringComparison.OrdinalIgnoreCase)
            || stem.Equals("AUX", StringComparison.OrdinalIgnoreCase)
            || stem.Equals("NUL", StringComparison.OrdinalIgnoreCase))
            return true;
        return stem.Length == 4
            && (stem.StartsWith("COM", StringComparison.OrdinalIgnoreCase)
                || stem.StartsWith("LPT", StringComparison.OrdinalIgnoreCase))
            && stem[3] is >= '1' and <= '9';
    }
}
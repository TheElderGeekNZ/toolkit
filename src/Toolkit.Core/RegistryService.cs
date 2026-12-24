namespace Toolkit.Core;

public static class RegistryService
{
    public static CoreResult<RegistryPath> ParsePath(string path)
    {
        var trimmed = path.Trim();
        if (trimmed.Length == 0)
            return CoreResult<RegistryPath>.Fail("A registry path is required.");

        var slash = trimmed.IndexOf('\\');
        var hiveText = slash < 0 ? trimmed : trimmed[..slash];
        var subKey = slash < 0 ? "" : trimmed[(slash + 1)..].Trim('\\');
        var hive = CanonicalHive(hiveText);
        if (hive is null)
            return CoreResult<RegistryPath>.Fail("That registry hive is not supported.");
        return CoreResult<RegistryPath>.Success(new RegistryPath(hive, subKey));
    }

    public static RegistryValueRow FormatValue(string name, string kind, object? value, string? expanded)
    {
        var display = name.Length == 0 ? "(Default)" : name;
        var data = FormatData(kind, value);
        var expandedText = kind == "REG_EXPAND_SZ" ? expanded ?? "" : "";
        return new RegistryValueRow(display, kind, data, expandedText);
    }

    public static IReadOnlyList<RegistryMatch> Search(RegistryKeyContents contents, string query)
    {
        var matches = new List<RegistryMatch>();
        foreach (var child in contents.ChildNames)
        {
            if (query.Length == 0 || Contains(child, query))
                matches.Add(new RegistryMatch("Key", child, ""));
        }

        foreach (var value in contents.Values)
        {
            if (query.Length == 0 || ValueMatches(value, query))
            {
                var detail = value.Expanded.Length == 0 ? value.Data : value.Data + " " + value.Expanded;
                matches.Add(new RegistryMatch(value.Kind, value.Name, detail));
            }
        }

        return matches;
    }

    private static string? CanonicalHive(string hive)
    {
        if (hive.Equals("HKEY_CURRENT_USER", StringComparison.OrdinalIgnoreCase) ||
            hive.Equals("HKCU", StringComparison.OrdinalIgnoreCase))
            return "HKEY_CURRENT_USER";
        if (hive.Equals("HKEY_LOCAL_MACHINE", StringComparison.OrdinalIgnoreCase) ||
            hive.Equals("HKLM", StringComparison.OrdinalIgnoreCase))
            return "HKEY_LOCAL_MACHINE";
        return null;
    }

    private static string FormatData(string kind, object? value)
    {
        if (value is null)
            return "";
        if (kind == "REG_SZ" || kind == "REG_EXPAND_SZ")
            return value as string ?? "";
        if (kind == "REG_MULTI_SZ")
            return value is string[] parts ? string.Join(" ", parts) : "";
        if (kind == "REG_DWORD" && value is int dword)
            return unchecked((uint)dword).ToString();
        if (kind == "REG_QWORD" && value is long qword)
            return unchecked((ulong)qword).ToString();
        if (value is byte[] bytes)
            return ToHex(bytes);
        return value.ToString() ?? "";
    }

    private static string ToHex(byte[] bytes)
    {
        if (bytes.Length == 0)
            return "";
        var parts = new string[bytes.Length];
        for (var i = 0; i < bytes.Length; i++)
            parts[i] = bytes[i].ToString("X2");
        return string.Join(" ", parts);
    }

    private static bool ValueMatches(RegistryValueRow value, string query)
    {
        if (Contains(value.Name, query))
            return true;
        if (IsHexKind(value))
            return value.Expanded.Length > 0 && Contains(value.Expanded, query);
        return Contains(value.Data, query) || (value.Expanded.Length > 0 && Contains(value.Expanded, query));
    }

    private static bool IsHexKind(RegistryValueRow value) =>
        value.Kind == "REG_BINARY" ||
        (value.Kind is not ("REG_SZ" or "REG_EXPAND_SZ" or "REG_MULTI_SZ" or "REG_DWORD" or "REG_QWORD") &&
         value.Data.Length > 0);

    private static bool Contains(string text, string query) =>
        text.Contains(query, StringComparison.OrdinalIgnoreCase);
}
namespace Toolkit.Core;

public static class ConnectionService
{
    public static CoreResult<IReadOnlyList<ConnectionEntry>> List(IConnectionSource source)
    {
        var list = source.List();
        if (!list.Ok)
            return list;

        var sorted = (list.Value ?? [])
            .OrderBy(row => row.ProcessName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Pid)
            .ThenBy(row => row.Protocol == "TCP" ? 0 : 1)
            .ThenBy(row => row.Local, StringComparer.Ordinal)
            .ThenBy(row => row.Remote, StringComparer.Ordinal)
            .ToList();
        return CoreResult<IReadOnlyList<ConnectionEntry>>.Success(sorted);
    }

    public static IReadOnlyList<ConnectionEntry> Filter(IReadOnlyList<ConnectionEntry> rows, string filter)
    {
        if (filter.Length == 0)
            return rows;

        return rows
            .Where(row =>
                row.ProcessName.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                row.Pid.ToString(System.Globalization.CultureInfo.InvariantCulture).Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                row.Local.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                row.Remote.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }
}
namespace Toolkit.Core;

public static class ProcessService
{
    public static CoreResult<IReadOnlyList<ProcessEntry>> List(IProcessSource source)
    {
        var list = source.List();
        if (!list.Ok)
            return CoreResult<IReadOnlyList<ProcessEntry>>.Fail("The process list could not be read.");

        var sorted = list.Value!
            .OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Pid)
            .ThenBy(row => row.Name, StringComparer.Ordinal)
            .ToList();
        return CoreResult<IReadOnlyList<ProcessEntry>>.Success(sorted);
    }

    public static IReadOnlyList<ProcessEntry> Filter(IReadOnlyList<ProcessEntry> processes, string filter)
    {
        if (filter.Length == 0)
            return processes;

        return processes
            .Where(row => row.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    public static CoreResult<bool> End(IProcessSource source, int pid, int selfPid)
    {
        if (pid == selfPid)
            return CoreResult<bool>.Fail("Toolkit cannot end itself.");

        var end = source.End(pid);
        if (!end.Ok)
            return CoreResult<bool>.Fail("The process could not be ended.");

        return CoreResult<bool>.Success(true);
    }
}

using System.IO;

namespace Toolkit.App.Tools.Rename;

public sealed class WindowsFolderRename
{
    public IReadOnlyList<string> ListFiles(string folder)
    {
        return Directory.EnumerateFiles(folder)
            .Select(path => Path.GetFileName(path))
            .ToList();
    }

    public IReadOnlyList<string> ListOccupied(string folder)
    {
        var files = new HashSet<string>(ListFiles(folder), StringComparer.Ordinal);
        return Directory.EnumerateFileSystemEntries(folder)
            .Select(path => Path.GetFileName(path))
            .Where(name => !files.Contains(name))
            .ToList();
    }

    public void Apply(string folder, IReadOnlyList<Toolkit.Core.RenameRow> rows)
    {
        var pending = rows
            .Where(row => !string.Equals(row.Current, row.Proposed, StringComparison.Ordinal))
            .ToList();
        var parked = new List<(string Temp, string Proposed)>();
        while (pending.Count > 0)
        {
            var direct = pending.FirstOrDefault(row => !NeedsDetour(row, pending));
            if (direct is null)
            {
                var row = pending[0];
                var temp = TemporaryName(folder, rows, parked);
                Move(folder, row.Current, temp);
                parked.Add((temp, row.Proposed));
                pending.Remove(row);
                continue;
            }

            Move(folder, direct.Current, direct.Proposed);
            pending.Remove(direct);
        }

        foreach (var (temp, proposed) in parked)
            Move(folder, temp, proposed);
    }

    private static bool NeedsDetour(Toolkit.Core.RenameRow candidate, List<Toolkit.Core.RenameRow> pending)
    {
        if (string.Equals(candidate.Current, candidate.Proposed, StringComparison.OrdinalIgnoreCase))
            return true;
        return pending.Any(row => !ReferenceEquals(row, candidate)
            && string.Equals(row.Current, candidate.Proposed, StringComparison.OrdinalIgnoreCase));
    }

    private static string TemporaryName(
        string folder,
        IReadOnlyList<Toolkit.Core.RenameRow> rows,
        List<(string Temp, string Proposed)> parked)
    {
        var blocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            blocked.Add(row.Current);
            blocked.Add(row.Proposed);
        }

        foreach (var (temp, _) in parked)
            blocked.Add(temp);

        for (var index = 0; index < 1000; index++)
        {
            var name = ".toolkit-rename-" + Guid.NewGuid().ToString("N");
            if (blocked.Contains(name))
                continue;
            var path = Path.Combine(folder, name);
            if (File.Exists(path) || Directory.Exists(path))
                continue;
            return name;
        }

        throw new IOException("A temporary name could not be chosen.");
    }

    private static void Move(string folder, string from, string to)
    {
        File.Move(Path.Combine(folder, from), Path.Combine(folder, to));
    }
}
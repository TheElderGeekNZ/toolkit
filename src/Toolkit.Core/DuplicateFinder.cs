namespace Toolkit.Core;

public static class DuplicateFinder
{
    public static IReadOnlyList<DuplicateGroup> Group(IReadOnlyList<DuplicateFile>? files)
    {
        var cleaned = new List<DuplicateFile>();
        if (files is not null)
        {
            foreach (var file in files)
            {
                if (file is null)
                    continue;

                var path = file.Path ?? "";
                if (IsBlank(path) || file.Size < 0)
                    continue;

                cleaned.Add(new DuplicateFile(path, file.Name ?? "", file.Size, file.Hash ?? ""));
            }
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var unique = new List<DuplicateFile>();
        foreach (var file in cleaned)
        {
            if (!seen.Add(file.Path))
                continue;
            unique.Add(file);
        }

        var content = new Dictionary<(long Size, string Hash), List<DuplicateFile>>();
        var empty = new Dictionary<string, List<DuplicateFile>>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in unique)
        {
            if (file.Size == 0)
            {
                if (!empty.TryGetValue(file.Name, out var list))
                {
                    list = [];
                    empty[file.Name] = list;
                }
                list.Add(file);
            }
            else
            {
                var key = (file.Size, file.Hash);
                if (!content.TryGetValue(key, out var list))
                {
                    list = [];
                    content[key] = list;
                }
                list.Add(file);
            }
        }

        var groups = new List<List<DuplicateFile>>();
        foreach (var list in content.Values.Concat(empty.Values))
        {
            if (list.Count < 2)
                continue;
            list.Sort((left, right) => string.Compare(left.Path, right.Path, StringComparison.Ordinal));
            groups.Add(list);
        }

        groups.Sort((left, right) =>
        {
            var size = right[0].Size.CompareTo(left[0].Size);
            if (size != 0)
                return size;
            return string.Compare(left[0].Path, right[0].Path, StringComparison.Ordinal);
        });

        return groups.Select(list => new DuplicateGroup(list)).ToList();
    }

    private static bool IsBlank(string path) => path.All(ch => ch == ' ');
}

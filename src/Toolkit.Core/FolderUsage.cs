namespace Toolkit.Core;

public static class FolderUsage
{
    public static CoreResult<UsageReport> Summarize(IFolderListing listing, string folder)
    {
        if (IsBlank(folder))
            return CoreResult<UsageReport>.Fail("Choose a folder.");

        var root = listing.List(folder);
        if (!root.Ok)
            return CoreResult<UsageReport>.Fail("That folder could not be read.");

        var skipped = 0;
        var rows = new List<UsageRow>();
        try
        {
            foreach (var child in root.Value!)
            {
                if (child.IsLink)
                {
                    rows.Add(new UsageRow(child.Name, "Link", child.Length));
                    continue;
                }

                if (child.IsDirectory)
                {
                    var size = SizeOfDirectory(listing, Path.Combine(folder, child.Name), ref skipped);
                    rows.Add(new UsageRow(child.Name, "Folder", size));
                    continue;
                }

                rows.Add(new UsageRow(child.Name, "File", child.Length));
            }
        }
        catch (OverflowException)
        {
            return CoreResult<UsageReport>.Fail("That folder is too large.");
        }

        rows.Sort(CompareRows);
        return CoreResult<UsageReport>.Success(new UsageReport(rows, skipped));
    }

    private static long SizeOfDirectory(IFolderListing listing, string directory, ref int skipped)
    {
        var listed = listing.List(directory);
        if (!listed.Ok)
        {
            skipped++;
            return 0;
        }

        long total = 0;
        foreach (var child in listed.Value!)
        {
            long part;
            if (child.IsLink)
                part = child.Length;
            else if (child.IsDirectory)
                part = SizeOfDirectory(listing, Path.Combine(directory, child.Name), ref skipped);
            else
                part = child.Length;

            total = checked(total + part);
        }

        return total;
    }

    private static int CompareRows(UsageRow left, UsageRow right)
    {
        var bySize = right.Size.CompareTo(left.Size);
        if (bySize != 0)
            return bySize;
        var byIgnoreCase = string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase);
        if (byIgnoreCase != 0)
            return byIgnoreCase;
        return string.Compare(left.Name, right.Name, StringComparison.Ordinal);
    }

    private static bool IsBlank(string folder) => folder.All(ch => ch == ' ');
}

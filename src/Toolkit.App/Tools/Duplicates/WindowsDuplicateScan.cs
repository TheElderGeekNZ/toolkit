using System.IO;
using System.Security.Cryptography;
using Toolkit.Core;

namespace Toolkit.App.Tools.Duplicates;

public sealed class WindowsDuplicateScan
{
    public DuplicateScanResult Scan(IReadOnlyList<string> folders)
    {
        var files = new List<DuplicateFile>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var skipped = 0;
        var unreadable = false;
        foreach (var folder in folders)
        {
            if (!Walk(folder, files, seen, ref skipped, chosen: true))
                unreadable = true;
        }

        return new DuplicateScanResult(files, skipped, unreadable);
    }

    public void Copy(string source, string destinationFolder)
    {
        var destination = Path.Combine(destinationFolder, Path.GetFileName(source));
        if (File.Exists(destination))
            throw new IOException("A file with that name already exists.");
        File.Copy(source, destination);
    }

    public void Move(string source, string destinationFolder)
    {
        var destination = Path.Combine(destinationFolder, Path.GetFileName(source));
        if (File.Exists(destination))
            throw new IOException("A file with that name already exists.");
        File.Move(source, destination);
    }

    public void Delete(string path) => File.Delete(path);

    private static bool Walk(string directory, List<DuplicateFile> files, HashSet<string> seen, ref int skipped, bool chosen)
    {
        if (chosen)
        {
            try
            {
                if (File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint))
                    return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        string[] entries;
        try
        {
            entries = Directory.GetFileSystemEntries(directory);
        }
        catch (Exception)
        {
            if (chosen)
                return false;
            skipped++;
            return true;
        }

        foreach (var entry in entries)
        {
            try
            {
                var attributes = File.GetAttributes(entry);
                if (attributes.HasFlag(FileAttributes.ReparsePoint))
                    continue;
                if (attributes.HasFlag(FileAttributes.Directory))
                {
                    Walk(entry, files, seen, ref skipped, chosen: false);
                    continue;
                }

                if (!seen.Add(entry))
                    continue;

                var info = new FileInfo(entry);
                var size = info.Length;
                var hash = "";
                if (size > 0)
                {
                    using var stream = File.OpenRead(entry);
                    hash = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
                }

                files.Add(new DuplicateFile(entry, info.Name, size, hash));
            }
            catch (Exception)
            {
                skipped++;
            }
        }

        return true;
    }
}

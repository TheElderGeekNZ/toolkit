using System.IO;
using System.Security;
using Toolkit.Core;

namespace Toolkit.App.Tools.Disk;

public sealed class WindowsFolderListing : IFolderListing
{
    public CoreResult<IReadOnlyList<FolderChild>> List(string directory)
    {
        try
        {
            var children = new List<FolderChild>();
            foreach (var path in Directory.EnumerateFileSystemEntries(directory))
            {
                var name = Path.GetFileName(path);
                var attributes = File.GetAttributes(path);
                var isDirectory = attributes.HasFlag(FileAttributes.Directory);
                var isLink = attributes.HasFlag(FileAttributes.ReparsePoint);
                long length = 0;
                if (!isDirectory && !isLink)
                    length = new FileInfo(path).Length;
                children.Add(new FolderChild(name, isDirectory, isLink, length));
            }

            return CoreResult<IReadOnlyList<FolderChild>>.Success(children);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or SecurityException)
        {
            return CoreResult<IReadOnlyList<FolderChild>>.Fail(ex.Message);
        }
    }
}

namespace Toolkit.Core;

public interface IFolderListing
{
    CoreResult<IReadOnlyList<FolderChild>> List(string directory);
}

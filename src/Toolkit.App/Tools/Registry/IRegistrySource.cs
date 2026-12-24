using Toolkit.Core;

namespace Toolkit.App.Tools.Registry;

public interface IRegistrySource
{
    CoreResult<IReadOnlyList<string>> ListChildren(string path);
    CoreResult<RegistryKeyContents> Read(string path);
}

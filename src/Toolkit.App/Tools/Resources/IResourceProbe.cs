using Toolkit.Core;

namespace Toolkit.App.Tools.Resources;

public interface IResourceProbe
{
    CoreResult<ResourceCounters> Read();
}

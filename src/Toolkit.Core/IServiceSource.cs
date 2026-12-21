namespace Toolkit.Core;

public interface IServiceSource
{
    CoreResult<IReadOnlyList<ServiceEntry>> List();
    CoreResult<bool> SetStartType(string serviceName, string startType);
}
namespace Toolkit.Core;

public interface IPortProbe
{
    CoreResult<bool> Probe(string host, int port, int timeoutMilliseconds);
}
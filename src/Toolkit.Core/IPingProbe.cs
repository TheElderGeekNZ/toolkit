namespace Toolkit.Core;

public interface IPingProbe
{
    CoreResult<PingEcho> Send(string host, int ttl, int timeoutMilliseconds);
}
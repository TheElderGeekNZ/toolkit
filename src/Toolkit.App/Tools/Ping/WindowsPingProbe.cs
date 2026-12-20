using System.Net.NetworkInformation;
using Toolkit.Core;

namespace Toolkit.App.Tools.Ping;

public sealed class WindowsPingProbe : IPingProbe
{
    public CoreResult<PingEcho> Send(string host, int ttl, int timeoutMilliseconds)
    {
        try
        {
            using var ping = new System.Net.NetworkInformation.Ping();
            var reply = ping.Send(host, timeoutMilliseconds, new byte[32], new PingOptions(ttl, false));
            return reply.Status switch
            {
                IPStatus.Success => CoreResult<PingEcho>.Success(
                    new PingEcho(reply.Address?.ToString() ?? "", reply.RoundtripTime, false, true)),
                IPStatus.TtlExpired => CoreResult<PingEcho>.Success(
                    new PingEcho(reply.Address?.ToString() ?? "", reply.RoundtripTime, false, false)),
                IPStatus.TimedOut => CoreResult<PingEcho>.Success(
                    new PingEcho("", 0, true, false)),
                _ => CoreResult<PingEcho>.Fail("The host could not be reached.")
            };
        }
        catch (PingException)
        {
            return CoreResult<PingEcho>.Fail("The host could not be reached.");
        }
        catch (Exception)
        {
            return CoreResult<PingEcho>.Fail("The host could not be reached.");
        }
    }
}

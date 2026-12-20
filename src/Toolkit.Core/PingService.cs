namespace Toolkit.Core;

public static class PingService
{
    public static CoreResult<IReadOnlyList<PingEcho>> Ping(IPingProbe probe, string host)
    {
        var trimmed = Validate(host);
        if (!trimmed.Ok)
            return CoreResult<IReadOnlyList<PingEcho>>.Fail(trimmed.Error!);

        var echoes = new List<PingEcho>(4);
        for (var i = 0; i < 4; i++)
        {
            var send = probe.Send(trimmed.Value!, 128, 4_000);
            if (!send.Ok)
                return CoreResult<IReadOnlyList<PingEcho>>.Fail("The host could not be reached.");
            echoes.Add(send.Value!);
        }

        return CoreResult<IReadOnlyList<PingEcho>>.Success(echoes);
    }

    public static CoreResult<IReadOnlyList<TraceHop>> Trace(IPingProbe probe, string host)
    {
        var trimmed = Validate(host);
        if (!trimmed.Ok)
            return CoreResult<IReadOnlyList<TraceHop>>.Fail(trimmed.Error!);

        var hops = new List<TraceHop>();
        for (var ttl = 1; ttl <= 30; ttl++)
        {
            var send = probe.Send(trimmed.Value!, ttl, 4_000);
            if (!send.Ok)
                return CoreResult<IReadOnlyList<TraceHop>>.Fail("The host could not be reached.");

            var echo = send.Value!;
            hops.Add(new TraceHop(ttl, echo.Address, echo.RoundtripMilliseconds, echo.TimedOut, echo.Reached));
            if (echo.Reached)
                break;
        }

        return CoreResult<IReadOnlyList<TraceHop>>.Success(hops);
    }

    private static CoreResult<string> Validate(string host)
    {
        var trimmed = host.Trim();
        if (trimmed.Length == 0)
            return CoreResult<string>.Fail("Enter a host.");

        var kind = Uri.CheckHostName(trimmed);
        if (kind is not (UriHostNameType.IPv4 or UriHostNameType.Dns))
            return CoreResult<string>.Fail("Enter a hostname or IPv4 address.");

        return CoreResult<string>.Success(trimmed);
    }
}
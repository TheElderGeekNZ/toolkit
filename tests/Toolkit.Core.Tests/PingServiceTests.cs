using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class PingServiceTests
{
    private sealed class FakeProbe : IPingProbe
    {
        public List<(string Host, int Ttl, int Timeout)> Calls { get; } = [];
        public Queue<CoreResult<PingEcho>> Results { get; } = new();
        public CoreResult<PingEcho> DefaultResult { get; set; } =
            CoreResult<PingEcho>.Success(new PingEcho("127.0.0.1", 1, false, true));

        public CoreResult<PingEcho> Send(string host, int ttl, int timeoutMilliseconds)
        {
            Calls.Add((host, ttl, timeoutMilliseconds));
            return Results.Count > 0 ? Results.Dequeue() : DefaultResult;
        }
    }

    private static PingEcho Echo(string address, long ms, bool timedOut, bool reached) =>
        new(address, ms, timedOut, reached);

    [Fact]
    public void Blank_host_fails_without_calling_probe()
    {
        var probe = new FakeProbe();

        var emptyPing = PingService.Ping(probe, "");
        var spacesTrace = PingService.Trace(probe, "   ");

        Assert.False(emptyPing.Ok);
        Assert.Equal("Enter a host.", emptyPing.Error);
        Assert.False(spacesTrace.Ok);
        Assert.Equal("Enter a host.", spacesTrace.Error);
        Assert.Empty(probe.Calls);
    }

    [Fact]
    public void Ipv6_host_fails_without_calling_probe()
    {
        var probe = new FakeProbe();

        var ping = PingService.Ping(probe, "::1");
        var trace = PingService.Trace(probe, "::1");

        Assert.False(ping.Ok);
        Assert.Equal("Enter a hostname or IPv4 address.", ping.Error);
        Assert.False(trace.Ok);
        Assert.Equal("Enter a hostname or IPv4 address.", trace.Error);
        Assert.Empty(probe.Calls);
    }

    [Fact]
    public void Valid_hosts_reach_ping_four_times_with_fixed_timeout()
    {
        var ipv4 = new FakeProbe();
        var dns = new FakeProbe();

        var ipResult = PingService.Ping(ipv4, "  127.0.0.1  ");
        var nameResult = PingService.Ping(dns, "localhost");

        Assert.True(ipResult.Ok);
        Assert.True(nameResult.Ok);
        Assert.Equal(4, ipv4.Calls.Count);
        Assert.All(ipv4.Calls, call =>
        {
            Assert.Equal("127.0.0.1", call.Host);
            Assert.Equal(128, call.Ttl);
            Assert.Equal(4_000, call.Timeout);
        });
        Assert.Equal(4, dns.Calls.Count);
        Assert.Equal("localhost", dns.Calls[0].Host);
        Assert.Equal(4_000, dns.Calls[0].Timeout);
    }

    [Fact]
    public void Four_successful_echoes_are_returned_in_send_order()
    {
        var probe = new FakeProbe();
        probe.Results.Enqueue(CoreResult<PingEcho>.Success(Echo("10.0.0.1", 1, false, true)));
        probe.Results.Enqueue(CoreResult<PingEcho>.Success(Echo("10.0.0.1", 2, false, true)));
        probe.Results.Enqueue(CoreResult<PingEcho>.Success(Echo("10.0.0.1", 3, false, true)));
        probe.Results.Enqueue(CoreResult<PingEcho>.Success(Echo("10.0.0.1", 4, false, true)));

        var result = PingService.Ping(probe, "127.0.0.1");

        Assert.True(result.Ok);
        Assert.Equal(new long[] { 1, 2, 3, 4 }, result.Value!.Select(echo => echo.RoundtripMilliseconds));
    }

    [Fact]
    public void Timed_out_ping_reply_is_kept()
    {
        var probe = new FakeProbe();
        probe.Results.Enqueue(CoreResult<PingEcho>.Success(Echo("10.0.0.1", 1, false, true)));
        probe.Results.Enqueue(CoreResult<PingEcho>.Success(Echo("", 0, true, false)));
        probe.Results.Enqueue(CoreResult<PingEcho>.Success(Echo("10.0.0.1", 3, false, true)));
        probe.Results.Enqueue(CoreResult<PingEcho>.Success(Echo("10.0.0.1", 4, false, true)));

        var result = PingService.Ping(probe, "127.0.0.1");

        Assert.True(result.Ok);
        Assert.Equal(4, result.Value!.Count);
        Assert.True(result.Value[1].TimedOut);
    }

    [Fact]
    public void Probe_failure_fails_ping()
    {
        var probe = new FakeProbe
        {
            DefaultResult = CoreResult<PingEcho>.Fail("ignored")
        };

        var result = PingService.Ping(probe, "127.0.0.1");

        Assert.False(result.Ok);
        Assert.Equal("The host could not be reached.", result.Error);
    }

    [Fact]
    public void Trace_stops_when_destination_is_reached()
    {
        var probe = new FakeProbe();
        probe.Results.Enqueue(CoreResult<PingEcho>.Success(Echo("10.0.0.1", 1, false, false)));
        probe.Results.Enqueue(CoreResult<PingEcho>.Success(Echo("10.0.0.2", 2, false, false)));
        probe.Results.Enqueue(CoreResult<PingEcho>.Success(Echo("127.0.0.1", 3, false, true)));

        var result = PingService.Trace(probe, "127.0.0.1");

        Assert.True(result.Ok);
        Assert.Equal(3, result.Value!.Count);
        Assert.Equal(1, result.Value[0].Hop);
        Assert.Equal(2, result.Value[1].Hop);
        Assert.Equal(3, result.Value[2].Hop);
        Assert.Equal(3, probe.Calls.Count);
        Assert.Equal(1, probe.Calls[0].Ttl);
        Assert.Equal(4_000, probe.Calls[0].Timeout);
    }

    [Fact]
    public void Trace_without_reach_returns_thirty_hops()
    {
        var probe = new FakeProbe
        {
            DefaultResult = CoreResult<PingEcho>.Success(Echo("10.0.0.1", 1, false, false))
        };

        var result = PingService.Trace(probe, "127.0.0.1");

        Assert.True(result.Ok);
        Assert.Equal(30, result.Value!.Count);
        Assert.Equal(30, result.Value[29].Hop);
        Assert.Equal(30, probe.Calls.Count);
    }

    [Fact]
    public void Timed_out_trace_hop_is_kept()
    {
        var probe = new FakeProbe();
        probe.Results.Enqueue(CoreResult<PingEcho>.Success(Echo("", 0, true, false)));
        probe.Results.Enqueue(CoreResult<PingEcho>.Success(Echo("127.0.0.1", 2, false, true)));

        var result = PingService.Trace(probe, "127.0.0.1");

        Assert.True(result.Ok);
        Assert.Equal(2, result.Value!.Count);
        Assert.True(result.Value[0].TimedOut);
        Assert.Equal(1, result.Value[0].Hop);
    }

    [Fact]
    public void Probe_failure_fails_trace()
    {
        var probe = new FakeProbe
        {
            DefaultResult = CoreResult<PingEcho>.Fail("ignored")
        };

        var result = PingService.Trace(probe, "127.0.0.1");

        Assert.False(result.Ok);
        Assert.Equal("The host could not be reached.", result.Error);
    }
}
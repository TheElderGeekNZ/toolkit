using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class PortScanServiceTests
{
    private sealed class FakeProbe : IPortProbe
    {
        private readonly object _gate = new();
        public List<(string Host, int Port, int Timeout)> Calls { get; } = [];
        public HashSet<int> OpenPorts { get; } = [];
        public CoreResult<bool>? FailWith { get; set; }

        public CoreResult<bool> Probe(string host, int port, int timeoutMilliseconds)
        {
            lock (_gate)
                Calls.Add((host, port, timeoutMilliseconds));
            if (FailWith is not null)
                return FailWith!;
            return CoreResult<bool>.Success(OpenPorts.Contains(port));
        }
    }

    [Fact]
    public void Blank_host_fails_without_calling_probe()
    {
        var probe = new FakeProbe();

        var empty = PortScanService.Scan(probe, "", "1", "1024");
        var spaces = PortScanService.Scan(probe, "   ", "1", "1024");

        Assert.False(empty.Ok);
        Assert.Equal("Enter a host.", empty.Error);
        Assert.False(spaces.Ok);
        Assert.Equal("Enter a host.", spaces.Error);
        Assert.Empty(probe.Calls);
    }

    [Fact]
    public void Ipv6_host_fails_without_calling_probe()
    {
        var probe = new FakeProbe();

        var result = PortScanService.Scan(probe, "::1", "1", "1024");

        Assert.False(result.Ok);
        Assert.Equal("Enter a hostname or IPv4 address.", result.Error);
        Assert.Empty(probe.Calls);
    }

    [Fact]
    public void Bad_start_fails_without_calling_probe()
    {
        var probe = new FakeProbe();

        foreach (var start in new[] { "0", "65536", "abc" })
        {
            var result = PortScanService.Scan(probe, "127.0.0.1", start, "1024");
            Assert.False(result.Ok);
            Assert.Equal("Enter a start port from 1 to 65535.", result.Error);
        }

        Assert.Empty(probe.Calls);
    }

    [Fact]
    public void Bad_end_fails_without_calling_probe()
    {
        var probe = new FakeProbe();

        foreach (var end in new[] { "0", "65536", "abc" })
        {
            var result = PortScanService.Scan(probe, "127.0.0.1", "1", end);
            Assert.False(result.Ok);
            Assert.Equal("Enter an end port from 1 to 65535.", result.Error);
        }

        Assert.Empty(probe.Calls);
    }

    [Fact]
    public void Start_greater_than_end_fails_without_calling_probe()
    {
        var probe = new FakeProbe();

        var result = PortScanService.Scan(probe, "127.0.0.1", "80", "79");

        Assert.False(result.Ok);
        Assert.Equal("Start port must be at most the end port.", result.Error);
        Assert.Empty(probe.Calls);
    }

    [Fact]
    public void Valid_hosts_reach_probe_with_fixed_timeout()
    {
        var ipv4 = new FakeProbe();
        var dns = new FakeProbe();

        var ipResult = PortScanService.Scan(ipv4, "  127.0.0.1  ", "80", "80");
        var nameResult = PortScanService.Scan(dns, "localhost", "80", "80");

        Assert.True(ipResult.Ok);
        Assert.True(nameResult.Ok);
        Assert.Equal("127.0.0.1", ipv4.Calls.Single().Host);
        Assert.Equal(80, ipv4.Calls.Single().Port);
        Assert.Equal(1_000, ipv4.Calls.Single().Timeout);
        Assert.Equal("localhost", dns.Calls.Single().Host);
        Assert.Equal(1_000, dns.Calls.Single().Timeout);
    }

    [Fact]
    public void Open_ports_are_returned_sorted()
    {
        var probe = new FakeProbe();
        probe.OpenPorts.Add(443);
        probe.OpenPorts.Add(80);

        var result = PortScanService.Scan(probe, "127.0.0.1", "79", "443");

        Assert.True(result.Ok);
        Assert.Equal(new[] { 80, 443 }, result.Value);
    }

    [Fact]
    public void All_closed_succeeds_with_empty_list()
    {
        var probe = new FakeProbe();

        var result = PortScanService.Scan(probe, "127.0.0.1", "1", "3");

        Assert.True(result.Ok);
        Assert.Empty(result.Value!);
    }

    [Fact]
    public void Probe_failure_fails_the_scan()
    {
        var probe = new FakeProbe
        {
            FailWith = CoreResult<bool>.Fail("ignored")
        };

        var result = PortScanService.Scan(probe, "127.0.0.1", "80", "80");

        Assert.False(result.Ok);
        Assert.Equal("The host could not be reached.", result.Error);
    }
}
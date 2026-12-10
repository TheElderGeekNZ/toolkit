using System.Net;
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class DnsLookupServiceTests
{
    private static readonly IPAddress First = IPAddress.Parse("192.0.2.1");
    private static readonly IPAddress Second = IPAddress.Parse("192.0.2.2");

    [Fact]
    public void Blank_name_does_not_query()
    {
        var transport = new FakeTransport();
        var service = new DnsLookupService(transport, new FakeResolvers(First));

        Assert.Equal("Enter a name.", service.Lookup("").Error);
        Assert.Equal("Enter a name.", service.Lookup("   ").Error);
        Assert.Empty(transport.Calls);
    }

    [Fact]
    public void Invalid_names_do_not_query()
    {
        var transport = new FakeTransport();
        var service = new DnsLookupService(transport, new FakeResolvers(First));

        Assert.Equal("Enter a valid DNS name.", service.Lookup("bad..name").Error);
        Assert.Equal("Enter a valid DNS name.", service.Lookup(".").Error);
        Assert.Equal("Enter a valid DNS name.", service.Lookup(new string('a', 64) + ".com").Error);
        Assert.Empty(transport.Calls);
    }

    [Fact]
    public void No_servers_fails_before_a_query()
    {
        var transport = new FakeTransport();
        var result = new DnsLookupService(transport, new FakeResolvers()).Lookup("example.com");

        Assert.Equal("No DNS servers were found.", result.Error);
        Assert.Empty(transport.Calls);
    }

    [Fact]
    public void Second_server_answers_and_receives_the_other_types()
    {
        var transport = new FakeTransport { FailServers = { First } };
        var service = new DnsLookupService(transport, new FakeResolvers(First, Second));

        var result = service.Lookup("example.com");

        Assert.True(result.Ok);
        Assert.Equal("93.184.216.34", Assert.Single(result.Value!.Records).Data);
        Assert.Equal([DnsRecordType.A], transport.Calls.Where(call => call.Server.Equals(First)).Select(call => call.Type));
        Assert.Equal(
            [DnsRecordType.A, DnsRecordType.Aaaa, DnsRecordType.Cname, DnsRecordType.Mx, DnsRecordType.Ns, DnsRecordType.Txt],
            transport.Calls.Where(call => call.Server.Equals(Second)).Select(call => call.Type));
    }

    [Fact]
    public void Every_server_throwing_does_not_respond()
    {
        var transport = new FakeTransport { FailServers = { First, Second } };
        var result = new DnsLookupService(transport, new FakeResolvers(First, Second)).Lookup("example.com");

        Assert.Equal("The DNS server did not respond.", result.Error);
        Assert.All(transport.Calls, call => Assert.Equal(DnsRecordType.A, call.Type));
    }

    [Fact]
    public void Servfail_from_every_server_uses_the_failure_message()
    {
        var transport = new FakeTransport { Rcode = 2 };
        var result = new DnsLookupService(transport, new FakeResolvers(First)).Lookup("example.com");

        Assert.Equal("The DNS server failed the query.", result.Error);
    }

    [Fact]
    public void Refused_from_every_server_uses_the_refused_message()
    {
        var transport = new FakeTransport { Rcode = 5 };
        var result = new DnsLookupService(transport, new FakeResolvers(First)).Lookup("example.com");

        Assert.Equal("The DNS server refused the query.", result.Error);
    }

    [Fact]
    public void Nxdomain_on_a_stops_before_the_other_types()
    {
        var transport = new FakeTransport { Rcode = 3 };
        var result = new DnsLookupService(transport, new FakeResolvers(First)).Lookup("example.com");

        Assert.True(result.Ok);
        Assert.Empty(result.Value!.Records);
        Assert.Equal([DnsRecordType.A], transport.Calls.Select(call => call.Type));
    }

    [Fact]
    public void A_bad_response_is_not_read()
    {
        var transport = new FakeTransport { BadResponse = true };
        var result = new DnsLookupService(transport, new FakeResolvers(First, Second)).Lookup("example.com");

        Assert.Equal("The DNS response could not be read.", result.Error);
        Assert.Single(transport.Calls);
    }

    private sealed class FakeResolvers(params IPAddress[] servers) : IDnsResolverList
    {
        public IReadOnlyList<IPAddress> GetServers() => servers;
    }

    private sealed class FakeTransport : IDnsTransport
    {
        public List<IPAddress> FailServers { get; } = [];
        public List<(IPAddress Server, DnsRecordType Type)> Calls { get; } = [];
        public int Rcode { get; init; }
        public bool BadResponse { get; init; }

        public byte[] Query(IPAddress server, byte[] request, int timeoutMilliseconds)
        {
            var type = TypeOf(request);
            Calls.Add((server, type));
            if (FailServers.Contains(server))
                throw new IOException("down");
            if (BadResponse)
                return [0, 1];
            var id = (ushort)((request[0] << 8) | request[1]);
            var rdata = type == DnsRecordType.A ? new byte[] { 93, 184, 216, 34 } : [];
            if (type != DnsRecordType.A && Rcode == 0)
                return Empty(id);
            return DnsPackets.Response(id, Rcode, type, rdata);
        }

        private static byte[] Empty(ushort id)
        {
            var packet = DnsPackets.Response(id, 0, DnsRecordType.A, [1, 2, 3, 4]);
            packet[6] = 0;
            packet[7] = 0;
            return packet[..^16];
        }

        private static DnsRecordType TypeOf(byte[] request)
        {
            var code = (request[^4] << 8) | request[^3];
            return code switch
            {
                1 => DnsRecordType.A,
                28 => DnsRecordType.Aaaa,
                5 => DnsRecordType.Cname,
                15 => DnsRecordType.Mx,
                2 => DnsRecordType.Ns,
                16 => DnsRecordType.Txt,
                _ => throw new InvalidOperationException("type")
            };
        }
    }
}

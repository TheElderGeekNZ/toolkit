using System.Net;
using System.Text;
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class DnsMessageTests
{
    [Fact]
    public void A_record_returns_the_address_and_ttl()
    {
        var packet = DnsPackets.Response(0x1234, 0, DnsRecordType.A, [93, 184, 216, 34]);

        var result = DnsMessage.Parse(packet, 0x1234);

        Assert.True(result.Ok);
        var record = Assert.Single(result.Value!.Records);
        Assert.Equal(DnsRecordType.A, record.Type);
        Assert.Equal("example.com", record.Name);
        Assert.Equal(60, record.Ttl);
        Assert.Equal("93.184.216.34", record.Data);
        Assert.Equal(0, result.Value.Rcode);
    }

    [Fact]
    public void Aaaa_record_returns_ipv6_text()
    {
        var address = IPAddress.Parse("2606:2800:220:1:248:1893:25c8:1946");
        var result = DnsMessage.Parse(DnsPackets.Response(1, 0, DnsRecordType.Aaaa, address.GetAddressBytes()), 1);

        Assert.Equal("2606:2800:220:1:248:1893:25c8:1946", Assert.Single(result.Value!.Records).Data);
    }

    [Fact]
    public void Cname_ns_mx_and_txt_return_their_data()
    {
        var cname = DnsMessage.Parse(DnsPackets.Response(1, 0, DnsRecordType.Cname, DnsPackets.Name("www.example.com")), 1);
        var ns = DnsMessage.Parse(DnsPackets.Response(1, 0, DnsRecordType.Ns, DnsPackets.Name("ns1.example.com")), 1);
        var mxData = new byte[] { 0, 10 }.Concat(DnsPackets.Name("mail.example.com")).ToArray();
        var mx = DnsMessage.Parse(DnsPackets.Response(1, 0, DnsRecordType.Mx, mxData), 1);
        var txt = DnsMessage.Parse(DnsPackets.Response(1, 0, DnsRecordType.Txt, Txt("v=spf1", "-all")), 1);

        Assert.Equal("www.example.com", Assert.Single(cname.Value!.Records).Data);
        Assert.Equal("ns1.example.com", Assert.Single(ns.Value!.Records).Data);
        Assert.Equal("10 mail.example.com", Assert.Single(mx.Value!.Records).Data);
        Assert.Equal("v=spf1-all", Assert.Single(txt.Value!.Records).Data);
    }

    [Fact]
    public void Compressed_name_pointer_is_followed()
    {
        var result = DnsMessage.Parse(DnsPackets.Response(1, 0, DnsRecordType.A, [93, 184, 216, 34], compressName: true), 1);

        Assert.Equal("example.com", Assert.Single(result.Value!.Records).Name);
    }

    [Fact]
    public void Nxdomain_succeeds_with_no_records()
    {
        var result = DnsMessage.Parse(DnsPackets.Response(1, 3, DnsRecordType.A, []), 1);

        Assert.True(result.Ok);
        Assert.Empty(result.Value!.Records);
        Assert.Equal(3, result.Value.Rcode);
    }

    [Fact]
    public void Short_response_and_wrong_id_cannot_be_read()
    {
        var packet = DnsPackets.Response(0x1234, 0, DnsRecordType.A, [93, 184, 216, 34]);

        Assert.Equal("The DNS response could not be read.", DnsMessage.Parse(new byte[11], 1).Error);
        Assert.Equal("The DNS response could not be read.", DnsMessage.Parse(packet, 1).Error);
    }

    [Fact]
    public void Null_mx_shows_the_root()
    {
        var result = DnsMessage.Parse(DnsPackets.Response(1, 0, DnsRecordType.Mx, [0, 0, 0]), 1);

        Assert.Equal("0 .", Assert.Single(result.Value!.Records).Data);
    }

    private static byte[] Txt(params string[] parts)
    {
        using var message = new MemoryStream();
        foreach (var part in parts)
        {
            var bytes = Encoding.ASCII.GetBytes(part);
            message.WriteByte((byte)bytes.Length);
            message.Write(bytes);
        }

        return message.ToArray();
    }
}

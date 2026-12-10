using System.Text;
using Toolkit.Core;

namespace Toolkit.Core.Tests;

public static class DnsPackets
{
    public static byte[] Response(ushort id, int rcode, DnsRecordType type, byte[] rdata, bool compressName = true)
    {
        var name = Encoding.ASCII.GetBytes("example.com");
        using var message = new MemoryStream();
        void U16(ushort value)
        {
            message.WriteByte((byte)(value >> 8));
            message.WriteByte((byte)value);
        }

        U16(id);
        message.WriteByte(0x81);
        message.WriteByte((byte)(0x80 | rcode));
        U16(1);
        U16(rcode == 3 ? (ushort)0 : (ushort)1);
        U16(0);
        U16(0);
        message.WriteByte(7);
        message.Write(name, 0, 7);
        message.WriteByte(3);
        message.Write(name, 8, 3);
        message.WriteByte(0);
        U16(Code(type));
        U16(1);
        if (rcode == 3)
            return message.ToArray();

        if (compressName)
        {
            message.WriteByte(0xC0);
            message.WriteByte(0x0C);
        }
        else
        {
            message.WriteByte(7);
            message.Write(name, 0, 7);
            message.WriteByte(3);
            message.Write(name, 8, 3);
            message.WriteByte(0);
        }

        U16(Code(type));
        U16(1);
        message.WriteByte(0);
        message.WriteByte(0);
        message.WriteByte(0);
        message.WriteByte(60);
        U16((ushort)rdata.Length);
        message.Write(rdata);
        return message.ToArray();
    }

    public static ushort Code(DnsRecordType type) => type switch
    {
        DnsRecordType.A => 1,
        DnsRecordType.Ns => 2,
        DnsRecordType.Cname => 5,
        DnsRecordType.Mx => 15,
        DnsRecordType.Txt => 16,
        DnsRecordType.Aaaa => 28,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    public static byte[] Name(string value)
    {
        using var message = new MemoryStream();
        foreach (var label in value.Split('.'))
        {
            var bytes = Encoding.ASCII.GetBytes(label);
            message.WriteByte((byte)bytes.Length);
            message.Write(bytes);
        }

        message.WriteByte(0);
        return message.ToArray();
    }
}

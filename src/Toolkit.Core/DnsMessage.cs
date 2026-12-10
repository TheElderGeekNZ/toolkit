using System.Net;
using System.Text;

namespace Toolkit.Core;

public static class DnsMessage
{
    private const string BadResponse = "The DNS response could not be read.";

    public static byte[] CreateQuery(string asciiName, DnsRecordType type, ushort id)
    {
        using var message = new MemoryStream();
        WriteU16(message, id);
        WriteU16(message, 0x0100);
        WriteU16(message, 1);
        WriteU16(message, 0);
        WriteU16(message, 0);
        WriteU16(message, 0);
        foreach (var label in asciiName.Split('.'))
        {
            var bytes = Encoding.ASCII.GetBytes(label);
            message.WriteByte((byte)bytes.Length);
            message.Write(bytes);
        }

        message.WriteByte(0);
        WriteU16(message, Code(type));
        WriteU16(message, 1);
        return message.ToArray();
    }

    public static CoreResult<DnsAnswer> Parse(byte[] response, ushort id)
    {
        if (response.Length < 12 || ReadU16(response, 0) != id || (response[2] & 0x80) == 0)
            return CoreResult<DnsAnswer>.Fail(BadResponse);

        var offset = 12;
        var questions = ReadU16(response, 4);
        var answers = ReadU16(response, 6);
        for (var index = 0; index < questions; index++)
        {
            if (!TrySkipName(response, ref offset) || offset + 4 > response.Length)
                return CoreResult<DnsAnswer>.Fail(BadResponse);
            offset += 4;
        }

        var records = new List<DnsRecord>();
        for (var index = 0; index < answers; index++)
        {
            if (!TryReadName(response, ref offset, out var owner))
                return CoreResult<DnsAnswer>.Fail(BadResponse);
            if (offset + 10 > response.Length)
                return CoreResult<DnsAnswer>.Fail(BadResponse);
            var typeCode = ReadU16(response, offset);
            var ttlValue = ((uint)response[offset + 4] << 24) | ((uint)response[offset + 5] << 16) | ((uint)response[offset + 6] << 8) | response[offset + 7];
            var ttl = ttlValue > int.MaxValue ? int.MaxValue : (int)ttlValue;
            var length = ReadU16(response, offset + 8);
            offset += 10;
            if (offset + length > response.Length)
                return CoreResult<DnsAnswer>.Fail(BadResponse);
            if (TryReadData(response, offset, length, typeCode, out var data) && TryType(typeCode, out var type))
                records.Add(new DnsRecord(type, owner, ttl, data));
            offset += length;
        }

        return CoreResult<DnsAnswer>.Success(new DnsAnswer(records, response[3] & 0x0F));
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

    private static bool TryReadData(byte[] message, int offset, int length, int typeCode, out string data)
    {
        data = "";
        if (typeCode == 1 && length == 4)
        {
            data = new IPAddress(message.AsSpan(offset, 4)).ToString();
            return true;
        }

        if (typeCode == 28 && length == 16)
        {
            data = new IPAddress(message.AsSpan(offset, 16)).ToString();
            return true;
        }

        if (typeCode is 2 or 5)
            return TryReadDataName(message, offset, length, out data);

        if (typeCode == 15 && length >= 2)
        {
            var preference = ReadU16(message, offset);
            if (!TryReadDataName(message, offset + 2, length - 2, out var host))
                return false;
            data = preference + " " + host;
            return true;
        }

        if (typeCode == 16)
        {
            var cursor = offset;
            var end = offset + length;
            var text = new StringBuilder();
            while (cursor < end)
            {
                var count = message[cursor];
                cursor++;
                if (cursor + count > end)
                    return false;
                text.Append(Encoding.Latin1.GetString(message, cursor, count));
                cursor += count;
            }

            data = text.ToString();
            return true;
        }

        return false;
    }

    private static bool TryReadDataName(byte[] message, int offset, int length, out string name)
    {
        var end = offset + length;
        var cursor = offset;
        return TryReadName(message, ref cursor, out name) && cursor == end;
    }

    private static bool TrySkipName(byte[] message, ref int offset) => TryReadName(message, ref offset, out _);

    private static bool TryReadName(byte[] message, ref int offset, out string name)
    {
        name = "";
        var labels = new List<string>();
        var position = offset;
        var end = -1;
        var guard = 0;
        while (position < message.Length && guard++ < 64)
        {
            var length = message[position];
            if (length == 0)
            {
                if (end < 0)
                    end = position + 1;
                name = labels.Count == 0 ? "." : string.Join('.', labels);
                offset = end;
                return true;
            }

            if ((length & 0xC0) == 0xC0)
            {
                if (position + 1 >= message.Length)
                    return false;
                if (end < 0)
                    end = position + 2;
                position = ((length & 0x3F) << 8) | message[position + 1];
                continue;
            }

            if ((length & 0xC0) != 0 || position + 1 + length > message.Length)
                return false;
            labels.Add(Encoding.ASCII.GetString(message, position + 1, length));
            position += length + 1;
        }

        return false;
    }

    private static bool TryType(int code, out DnsRecordType type)
    {
        type = code switch
        {
            1 => DnsRecordType.A,
            2 => DnsRecordType.Ns,
            5 => DnsRecordType.Cname,
            15 => DnsRecordType.Mx,
            16 => DnsRecordType.Txt,
            28 => DnsRecordType.Aaaa,
            _ => default
        };
        return code is 1 or 2 or 5 or 15 or 16 or 28;
    }

    private static int ReadU16(byte[] message, int offset) => (message[offset] << 8) | message[offset + 1];

    private static void WriteU16(Stream message, ushort value)
    {
        message.WriteByte((byte)(value >> 8));
        message.WriteByte((byte)value);
    }
}

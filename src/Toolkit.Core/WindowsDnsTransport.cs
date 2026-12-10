using System.Net;
using System.Net.Sockets;

namespace Toolkit.Core;

public sealed class WindowsDnsTransport : IDnsTransport
{
    public byte[] Query(IPAddress server, byte[] request, int timeoutMilliseconds)
    {
        using var udp = new UdpClient();
        udp.Client.ReceiveTimeout = timeoutMilliseconds;
        udp.Client.SendTimeout = timeoutMilliseconds;
        udp.Connect(server, 53);
        udp.Send(request, request.Length);
        var remote = new IPEndPoint(IPAddress.Any, 0);
        var response = udp.Receive(ref remote);
        if (response.Length >= 3 && (response[2] & 0x02) != 0)
            return QueryTcp(server, request, timeoutMilliseconds);
        return response;
    }

    private static byte[] QueryTcp(IPAddress server, byte[] request, int timeoutMilliseconds)
    {
        using var client = new TcpClient();
        client.ReceiveTimeout = timeoutMilliseconds;
        client.SendTimeout = timeoutMilliseconds;
        client.Connect(server, 53);
        var stream = client.GetStream();
        stream.WriteByte((byte)(request.Length >> 8));
        stream.WriteByte((byte)request.Length);
        stream.Write(request);
        var lengthBytes = ReadExact(stream, 2);
        var length = (lengthBytes[0] << 8) | lengthBytes[1];
        return ReadExact(stream, length);
    }

    private static byte[] ReadExact(NetworkStream stream, int length)
    {
        var buffer = new byte[length];
        var read = 0;
        while (read < length)
        {
            var count = stream.Read(buffer, read, length - read);
            if (count == 0)
                throw new IOException("The DNS server did not respond.");
            read += count;
        }

        return buffer;
    }
}

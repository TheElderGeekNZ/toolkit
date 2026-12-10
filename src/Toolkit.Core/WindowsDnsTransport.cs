using System.Net;
using System.Net.Sockets;

namespace Toolkit.Core;

public sealed class WindowsDnsTransport : IDnsTransport
{
    public byte[] Query(IPAddress server, byte[] request, int timeoutMilliseconds)
    {
        var deadline = Environment.TickCount64 + timeoutMilliseconds;
        using var udp = new UdpClient(server.AddressFamily);
        udp.Connect(server, 53);
        var receive = Remaining(deadline);
        udp.Client.ReceiveTimeout = receive;
        udp.Client.SendTimeout = receive;
        udp.Send(request, request.Length);
        var any = server.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any;
        var remote = new IPEndPoint(any, 0);
        var response = udp.Receive(ref remote);
        if (response.Length >= 3 && (response[2] & 0x02) != 0)
            return QueryTcp(server, request, deadline);
        return response;
    }

    private static byte[] QueryTcp(IPAddress server, byte[] request, long deadline)
    {
        using var client = new TcpClient(server.AddressFamily);
        var receive = Remaining(deadline);
        client.ReceiveTimeout = receive;
        client.SendTimeout = receive;
        ConnectWithin(client, server, receive);
        var stream = client.GetStream();
        stream.WriteByte((byte)(request.Length >> 8));
        stream.WriteByte((byte)request.Length);
        stream.Write(request);
        var lengthBytes = ReadExact(stream, 2, deadline);
        var length = (lengthBytes[0] << 8) | lengthBytes[1];
        return ReadExact(stream, length, deadline);
    }

    private static void ConnectWithin(TcpClient client, IPAddress server, int timeoutMilliseconds)
    {
        using var cancel = new CancellationTokenSource(timeoutMilliseconds);
        var connect = client.ConnectAsync(server, 53, cancel.Token).AsTask();
        try
        {
            if (!connect.Wait(timeoutMilliseconds))
            {
                cancel.Cancel();
                Observe(connect);
                throw new TimeoutException("The DNS server did not respond.");
            }
        }
        catch (AggregateException ex) when (ex.InnerException is OperationCanceledException)
        {
            throw new TimeoutException("The DNS server did not respond.");
        }
        catch (AggregateException ex) when (ex.InnerException is IOException or SocketException or TimeoutException)
        {
            throw ex.InnerException;
        }
    }

    private static void Observe(Task connect)
    {
        connect.ContinueWith(
            task => _ = task.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private static byte[] ReadExact(NetworkStream stream, int length, long deadline)
    {
        var buffer = new byte[length];
        var read = 0;
        while (read < length)
        {
            stream.ReadTimeout = Remaining(deadline);
            var count = stream.Read(buffer, read, length - read);
            if (count == 0)
                throw new IOException("The DNS server did not respond.");
            read += count;
        }

        return buffer;
    }

    private static int Remaining(long deadline)
    {
        var left = deadline - Environment.TickCount64;
        if (left <= 0)
            throw new TimeoutException("The DNS server did not respond.");
        return left > int.MaxValue ? int.MaxValue : (int)left;
    }
}

using System.Net;
using System.Net.Sockets;
using Toolkit.Core;

namespace Toolkit.App.Tools.Scan;

public sealed class WindowsPortProbe : IPortProbe
{
    public CoreResult<bool> Probe(string host, int port, int timeoutMilliseconds)
    {
        IPAddress? address;
        try
        {
            if (IPAddress.TryParse(host, out var parsed) && parsed.AddressFamily == AddressFamily.InterNetwork)
            {
                address = parsed;
            }
            else
            {
                address = System.Net.Dns.GetHostAddresses(host)
                    .FirstOrDefault(candidate => candidate.AddressFamily == AddressFamily.InterNetwork);
            }
        }
        catch (SocketException)
        {
            return CoreResult<bool>.Fail("The host could not be reached.");
        }
        catch (ArgumentException)
        {
            return CoreResult<bool>.Fail("The host could not be reached.");
        }

        if (address is null)
            return CoreResult<bool>.Fail("The host could not be reached.");

        try
        {
            using var client = new TcpClient(AddressFamily.InterNetwork);
            var connect = client.ConnectAsync(address, port);
            if (!connect.Wait(timeoutMilliseconds))
            {
                client.Close();
                Observe(connect);
                return CoreResult<bool>.Success(false);
            }

            connect.GetAwaiter().GetResult();
            return CoreResult<bool>.Success(client.Connected);
        }
        catch (AggregateException ex) when (ex.InnerException is SocketException socket)
        {
            return MapSocket(socket);
        }
        catch (SocketException ex)
        {
            return MapSocket(ex);
        }
        catch (ObjectDisposedException)
        {
            return CoreResult<bool>.Success(false);
        }
        catch (Exception)
        {
            return CoreResult<bool>.Fail("The host could not be reached.");
        }
    }

    private static void Observe(Task connect)
    {
        _ = connect.ContinueWith(
            task => _ = task.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private static CoreResult<bool> MapSocket(SocketException ex) => ex.SocketErrorCode switch
    {
        SocketError.HostDown => CoreResult<bool>.Fail("The host could not be reached."),
        SocketError.HostUnreachable => CoreResult<bool>.Fail("The host could not be reached."),
        SocketError.NetworkUnreachable => CoreResult<bool>.Fail("The host could not be reached."),
        SocketError.HostNotFound => CoreResult<bool>.Fail("The host could not be reached."),
        SocketError.NetworkDown => CoreResult<bool>.Fail("The host could not be reached."),
        SocketError.NetworkReset => CoreResult<bool>.Fail("The host could not be reached."),
        SocketError.SystemNotReady => CoreResult<bool>.Fail("The host could not be reached."),
        SocketError.TryAgain => CoreResult<bool>.Fail("The host could not be reached."),
        _ => CoreResult<bool>.Success(false)
    };
}

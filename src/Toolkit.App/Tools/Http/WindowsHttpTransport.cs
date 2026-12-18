using System.IO;
using System.Net.Http;
using System.Security.Authentication;
using Toolkit.Core;

namespace Toolkit.App.Tools.Http;

public sealed class WindowsHttpTransport : IHttpTransport
{
    public CoreResult<HttpResponseSnapshot> Send(HttpRequestDraft request, int timeoutMilliseconds)
    {
        try
        {
            using var client = new HttpClient
            {
                Timeout = TimeSpan.FromMilliseconds(timeoutMilliseconds)
            };

            using var message = new HttpRequestMessage(Map(request.Method), request.Url);
            if (request.Method is HttpMethodKind.Post or HttpMethodKind.Put)
            {
                var content = new StringContent(request.Body ?? "");
                content.Headers.ContentType = null;
                if (request.ContentType is not null)
                    content.Headers.TryAddWithoutValidation("Content-Type", request.ContentType);
                message.Content = content;
            }

            using var response = client.Send(message);
            var body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            return CoreResult<HttpResponseSnapshot>.Success(
                new HttpResponseSnapshot((int)response.StatusCode, body));
        }
        catch (TaskCanceledException)
        {
            return CoreResult<HttpResponseSnapshot>.Fail("The request timed out.");
        }
        catch (HttpRequestException ex) when (IsCertificateFailure(ex))
        {
            return CoreResult<HttpResponseSnapshot>.Fail("The certificate could not be verified.");
        }
        catch (AuthenticationException ex) when (IsCertificateMessage(ex.Message))
        {
            return CoreResult<HttpResponseSnapshot>.Fail("The certificate could not be verified.");
        }
        catch (AuthenticationException)
        {
            return CoreResult<HttpResponseSnapshot>.Fail("The request could not be completed.");
        }
        catch (HttpRequestException)
        {
            return CoreResult<HttpResponseSnapshot>.Fail("The request could not be completed.");
        }
        catch (IOException)
        {
            return CoreResult<HttpResponseSnapshot>.Fail("The request could not be completed.");
        }
    }

    private static HttpMethod Map(HttpMethodKind method) => method switch
    {
        HttpMethodKind.Get => HttpMethod.Get,
        HttpMethodKind.Post => HttpMethod.Post,
        HttpMethodKind.Put => HttpMethod.Put,
        HttpMethodKind.Delete => HttpMethod.Delete,
        _ => HttpMethod.Get
    };

    private static bool IsCertificateFailure(Exception ex)
    {
        for (Exception? current = ex; current is not null; current = current.InnerException)
        {
            if (current is AuthenticationException auth && IsCertificateMessage(auth.Message))
                return true;
        }

        return false;
    }

    private static bool IsCertificateMessage(string message) =>
        message.Contains("certificate", StringComparison.OrdinalIgnoreCase);
}

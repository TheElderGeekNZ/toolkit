namespace Toolkit.Core;

public interface IHttpTransport
{
    CoreResult<HttpResponseSnapshot> Send(HttpRequestDraft request, int timeoutMilliseconds);
}
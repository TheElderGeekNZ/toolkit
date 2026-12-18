namespace Toolkit.Core;

public static class HttpClientService
{
    public static CoreResult<HttpResponseSnapshot> Send(
        IHttpTransport transport,
        HttpRequestDraft request)
    {
        var url = request.Url.Trim();
        if (url.Length == 0)
            return CoreResult<HttpResponseSnapshot>.Fail("Enter a URL.");

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return CoreResult<HttpResponseSnapshot>.Fail("Enter an http or https URL.");
        }

        string? contentType = null;
        string? body = null;
        if (request.Method is HttpMethodKind.Post or HttpMethodKind.Put)
        {
            body = request.Body ?? "";
            var trimmedType = request.ContentType?.Trim();
            contentType = string.IsNullOrEmpty(trimmedType) ? null : trimmedType;
        }

        var draft = new HttpRequestDraft(url, request.Method, contentType, body);
        return transport.Send(draft, 30_000);
    }
}
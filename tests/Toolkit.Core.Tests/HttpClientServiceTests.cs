using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class HttpClientServiceTests
{
    private sealed class FakeTransport : IHttpTransport
    {
        public HttpRequestDraft? LastRequest { get; private set; }
        public int? LastTimeout { get; private set; }
        public CoreResult<HttpResponseSnapshot> Result { get; set; } =
            CoreResult<HttpResponseSnapshot>.Success(new HttpResponseSnapshot(200, "ok"));

        public CoreResult<HttpResponseSnapshot> Send(HttpRequestDraft request, int timeoutMilliseconds)
        {
            LastRequest = request;
            LastTimeout = timeoutMilliseconds;
            return Result;
        }
    }

    [Fact]
    public void Blank_url_fails_without_calling_transport()
    {
        var transport = new FakeTransport();

        var empty = HttpClientService.Send(transport, new HttpRequestDraft("", HttpMethodKind.Get, null, null));
        var spaces = HttpClientService.Send(transport, new HttpRequestDraft("   ", HttpMethodKind.Get, null, null));

        Assert.False(empty.Ok);
        Assert.Equal("Enter a URL.", empty.Error);
        Assert.False(spaces.Ok);
        Assert.Equal("Enter a URL.", spaces.Error);
        Assert.Null(transport.LastRequest);
    }

    [Fact]
    public void Non_http_url_fails_without_calling_transport()
    {
        var transport = new FakeTransport();

        var ftp = HttpClientService.Send(transport, new HttpRequestDraft("ftp://example.com", HttpMethodKind.Get, null, null));
        var host = HttpClientService.Send(transport, new HttpRequestDraft("example.com", HttpMethodKind.Get, null, null));
        var path = HttpClientService.Send(transport, new HttpRequestDraft("/path", HttpMethodKind.Get, null, null));

        Assert.False(ftp.Ok);
        Assert.Equal("Enter an http or https URL.", ftp.Error);
        Assert.False(host.Ok);
        Assert.Equal("Enter an http or https URL.", host.Error);
        Assert.False(path.Ok);
        Assert.Equal("Enter an http or https URL.", path.Error);
        Assert.Null(transport.LastRequest);
    }

    [Fact]
    public void Get_trims_url_and_uses_fixed_timeout()
    {
        var transport = new FakeTransport();

        var result = HttpClientService.Send(
            transport,
            new HttpRequestDraft("  https://example.com  ", HttpMethodKind.Get, "text/plain", "body"));

        Assert.True(result.Ok);
        Assert.Equal(200, result.Value!.StatusCode);
        Assert.Equal("ok", result.Value.Body);
        Assert.Equal("https://example.com", transport.LastRequest!.Url);
        Assert.Equal(HttpMethodKind.Get, transport.LastRequest.Method);
        Assert.Null(transport.LastRequest.ContentType);
        Assert.Null(transport.LastRequest.Body);
        Assert.Equal(30_000, transport.LastTimeout);
    }

    [Fact]
    public void Delete_strips_body_and_content_type()
    {
        var transport = new FakeTransport();

        HttpClientService.Send(
            transport,
            new HttpRequestDraft("https://example.com", HttpMethodKind.Delete, "text/plain", "body"));

        Assert.Equal(HttpMethodKind.Delete, transport.LastRequest!.Method);
        Assert.Null(transport.LastRequest.ContentType);
        Assert.Null(transport.LastRequest.Body);
    }

    [Fact]
    public void Post_keeps_body_and_content_type()
    {
        var transport = new FakeTransport();

        HttpClientService.Send(
            transport,
            new HttpRequestDraft("https://example.com", HttpMethodKind.Post, "application/json", """{"a":1}"""));

        Assert.Equal(HttpMethodKind.Post, transport.LastRequest!.Method);
        Assert.Equal("application/json", transport.LastRequest.ContentType);
        Assert.Equal("""{"a":1}""", transport.LastRequest.Body);
    }

    [Fact]
    public void Put_with_blank_content_type_sends_null_content_type()
    {
        var transport = new FakeTransport();

        HttpClientService.Send(
            transport,
            new HttpRequestDraft("https://example.com", HttpMethodKind.Put, "   ", "payload"));

        Assert.Equal(HttpMethodKind.Put, transport.LastRequest!.Method);
        Assert.Null(transport.LastRequest.ContentType);
        Assert.Equal("payload", transport.LastRequest.Body);
    }

    [Fact]
    public void Transport_failure_surfaces_error()
    {
        var transport = new FakeTransport
        {
            Result = CoreResult<HttpResponseSnapshot>.Fail("The request timed out.")
        };

        var result = HttpClientService.Send(
            transport,
            new HttpRequestDraft("https://example.com", HttpMethodKind.Get, null, null));

        Assert.False(result.Ok);
        Assert.Equal("The request timed out.", result.Error);
    }

    [Fact]
    public void Null_post_body_becomes_empty_string()
    {
        var transport = new FakeTransport();

        HttpClientService.Send(
            transport,
            new HttpRequestDraft("https://example.com", HttpMethodKind.Post, null, null));

        Assert.Equal("", transport.LastRequest!.Body);
        Assert.Null(transport.LastRequest.ContentType);
    }
}
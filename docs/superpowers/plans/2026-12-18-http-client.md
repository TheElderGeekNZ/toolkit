# HTTP Client Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a sidebar tool that sends one HTTP request and shows the status code and response body as text.

**Architecture:** `HttpClientService` in `Toolkit.Core` validates the URL and method, strips body and Content-Type for GET/DELETE, and calls `IHttpTransport` with a fixed 30 second timeout. `WindowsHttpTransport` in `Toolkit.App` is the only type that uses `HttpClient`. The view sends on a background thread and remembers the last URL.

**Tech Stack:** C# on .NET 10, WPF, xUnit, `System.Net.Http`. No new packages.

## Global Constraints

- The tool joins the existing WPF shell. `Toolkit.Core` owns request and response models, URL and method checks, and `IHttpTransport`. `Toolkit.App` owns the view and the real HTTP send.
- There is no new package. The assembly version stays `0.1.0`.
- Tests pass a fake transport. They never open the network, and they never construct a live `HttpClient` against a host.
- `WindowsHttpTransport` is the only type that uses `System.Net.Http.HttpClient`.
- The URL is trimmed before validation and before it is sent. A URL is blank when the trimmed text is empty.
- Only absolute `http` and `https` URLs are accepted.
- The timeout is fixed at 30_000 milliseconds.
- Redirects are followed automatically.
- Certificate errors fail the send. There is no switch to ignore TLS problems.
- Settings remember the last URL only. Method, Content-Type, and body are not saved.
- Send runs off the UI thread, using the same busy-flag pattern as DNS Lookup.
- GET and DELETE never send a body or a Content-Type header, even when those boxes have text.
- POST and PUT send the body string (which may be empty). When Content-Type is non-blank after trim, that value is set as the Content-Type header. When it is blank, no Content-Type header is sent.
- An HTTP 4xx or 5xx status is a successful tool result: the status code and body are shown. It is not a `CoreResult` failure.
- Sidebar entry `http` / HTTP Client, after Disk Analyzer.
- Blank URL: `Enter a URL.`
- Bad scheme or non-absolute URL: `Enter an http or https URL.`
- Timeout: `The request timed out.`
- Certificate failure: `The certificate could not be verified.`
- Other send failure: `The request could not be completed.`
- Success status line: `{code} · {n} characters` (or `character` when n is 1).
- Success that cannot be saved: `Settings could not be saved.`
- Work on branch `cursor/http-client-b45f` in `D:\Projects\Toolkit`. Do not create a worktree.
- Do not change git config. Set the author only in the commit command's environment: `GIT_AUTHOR_NAME` and `GIT_COMMITTER_NAME` are `Mark Winther`. `GIT_AUTHOR_EMAIL` and `GIT_COMMITTER_EMAIL` are `3792811+TheElderGeekNZ@users.noreply.github.com`.
- Do not push unless the user asks. Do not commit `toolkit-settings.json`.

## File structure

- Create: `src/Toolkit.Core/HttpMethodKind.cs`
- Create: `src/Toolkit.Core/HttpRequestDraft.cs`
- Create: `src/Toolkit.Core/HttpResponseSnapshot.cs`
- Create: `src/Toolkit.Core/IHttpTransport.cs`
- Create: `src/Toolkit.Core/HttpClientService.cs`
- Modify: `src/Toolkit.Core/SettingsDocument.cs` — `LastHttpUrl`
- Create: `tests/Toolkit.Core.Tests/HttpClientServiceTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`
- Create: `src/Toolkit.App/Tools/Http/WindowsHttpTransport.cs`
- Create: `src/Toolkit.App/Tools/Http/HttpClientToolModule.cs`
- Create: `src/Toolkit.App/Tools/Http/HttpClientViewModel.cs`
- Create: `src/Toolkit.App/Tools/Http/HttpClientView.xaml`
- Create: `src/Toolkit.App/Tools/Http/HttpClientView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs` — register after Disk Analyzer

---

### Task 1: Settings and HttpClientService

**Files:**
- Create the Core types listed above
- Modify: `src/Toolkit.Core/SettingsDocument.cs`
- Create: `tests/Toolkit.Core.Tests/HttpClientServiceTests.cs`
- Modify: `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs`

**Interfaces:**
- Consumes: `CoreResult<T>`
- Produces: `HttpMethodKind`, `HttpRequestDraft`, `HttpResponseSnapshot`, `IHttpTransport.Send`, `HttpClientService.Send`, `SettingsDocument.LastHttpUrl`

- [ ] **Step 1: Write the failing tests**

Add to `SettingsDocumentTests.cs`:

```csharp
[Fact]
public void Last_http_url_round_trips_and_null_loads_empty()
{
    var document = new SettingsDocument { LastHttpUrl = "https://example.com" };

    var loaded = SettingsDocument.FromJson(document.ToJson());
    var missing = SettingsDocument.FromJson("""{"lastHttpUrl":null}""");

    Assert.True(loaded.Ok);
    Assert.Equal("https://example.com", loaded.Value!.LastHttpUrl);
    Assert.True(missing.Ok);
    Assert.Equal("", missing.Value!.LastHttpUrl);
}
```

Create `tests/Toolkit.Core.Tests/HttpClientServiceTests.cs`:

```csharp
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
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/Toolkit.Core.Tests/Toolkit.Core.Tests.csproj --filter "FullyQualifiedName~HttpClientService|FullyQualifiedName~Last_http_url" -v q`

Expected: FAIL (types or property missing).

- [ ] **Step 3: Implement**

Add `LastHttpUrl` after `LastDiskFolder` on `SettingsDocument`, default `""`, coalesce null in `FromJson` with `document.LastHttpUrl ??= "";`.

Create the Core files:

```csharp
namespace Toolkit.Core;

public enum HttpMethodKind { Get, Post, Put, Delete }
```

```csharp
namespace Toolkit.Core;

public sealed record HttpRequestDraft(
    string Url,
    HttpMethodKind Method,
    string? ContentType,
    string? Body);
```

```csharp
namespace Toolkit.Core;

public sealed record HttpResponseSnapshot(
    int StatusCode,
    string Body);
```

```csharp
namespace Toolkit.Core;

public interface IHttpTransport
{
    CoreResult<HttpResponseSnapshot> Send(HttpRequestDraft request, int timeoutMilliseconds);
}
```

```csharp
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
```

- [ ] **Step 4: Run the suite**

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, no skipped tests.

- [ ] **Step 5: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.Core tests/Toolkit.Core.Tests
git commit -m "feat: add HTTP client service"
```

Do not stage the plan file.

---

### Task 2: HTTP client view

**Files:**
- Create: `src/Toolkit.App/Tools/Http/WindowsHttpTransport.cs`
- Create: `src/Toolkit.App/Tools/Http/HttpClientToolModule.cs`
- Create: `src/Toolkit.App/Tools/Http/HttpClientViewModel.cs`
- Create: `src/Toolkit.App/Tools/Http/HttpClientView.xaml`
- Create: `src/Toolkit.App/Tools/Http/HttpClientView.xaml.cs`
- Modify: `src/Toolkit.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `HttpClientService.Send`, `IHttpTransport`, `HttpRequestDraft`, `HttpResponseSnapshot`, `HttpMethodKind`, `LastHttpUrl`
- Produces: sidebar module `http` / `HTTP Client`

- [ ] **Step 1: Implement WindowsHttpTransport**

```csharp
using System.Net.Http;
using System.Net.Security;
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
                if (request.ContentType is not null)
                    content.Headers.TryAddWithoutValidation("Content-Type", request.ContentType);
                else
                    content.Headers.ContentType = null;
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
        catch (AuthenticationException)
        {
            return CoreResult<HttpResponseSnapshot>.Fail("The certificate could not be verified.");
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

    private static bool IsCertificateFailure(HttpRequestException ex) =>
        ex.InnerException is AuthenticationException
        || ex.InnerException is HttpIOException
        || ex.Message.Contains("certificate", StringComparison.OrdinalIgnoreCase)
        || ex.Message.Contains("SSL", StringComparison.OrdinalIgnoreCase)
        || ex.Message.Contains("TLS", StringComparison.OrdinalIgnoreCase);
}
```

`HttpClient` follows redirects by default. Do not set a custom `ServerCertificateCustomValidationCallback`. Prefer `ReadAsStringAsync().GetAwaiter().GetResult()` so the transport stays synchronous like DNS. If `StringContent` always forces a default media type, clear it with `content.Headers.ContentType = null` when `ContentType` is null so no Content-Type header is sent.

- [ ] **Step 2: Implement the view model and view**

Mirror `DnsViewModel` busy-flag and `Post` dispatcher pattern.

`HttpClientViewModel`:
- Restore `LastHttpUrl` on open. Method defaults to `"GET"`. Content-Type and body empty. `StatusCode` and `ResponseBody` empty. Status empty.
- `Methods` is `["GET", "POST", "PUT", "DELETE"]`. `SelectedMethod` is one of those strings.
- `SendCommand` clears `StatusCode`, `ResponseBody`, and `Status`, then `Task.Run` with busy flag.
- Build `HttpRequestDraft` from URL, mapped method, ContentType, Body.
- Call `HttpClientService.Send(_transport, draft)`.
- Success: set `StatusCode` to invariant decimal digits of the status, set `ResponseBody`, trim and save URL to `LastHttpUrl`, status `{code} · {n} character(s)` per the spec, then save settings.
- Failure: clear `StatusCode` and `ResponseBody`, show the error, do not change the saved URL.
- Save failure after success: keep the response, status `Settings could not be saved.`
- Enter in the URL box runs Send.

```csharp
private static HttpMethodKind MapMethod(string selected) => selected switch
{
    "POST" => HttpMethodKind.Post,
    "PUT" => HttpMethodKind.Put,
    "DELETE" => HttpMethodKind.Delete,
    _ => HttpMethodKind.Get
};
```

Status line helper:

```csharp
private static string SuccessStatus(int code, string body)
{
    var count = body.Length;
    var word = count == 1 ? "character" : "characters";
    return $"{code.ToString(CultureInfo.InvariantCulture)} · {count.ToString(CultureInfo.InvariantCulture)} {word}";
}
```

`HttpClientView.xaml`: DockPanel with bottom status, top row for URL + method ComboBox + Send, then Content-Type TextBox, Body multiline TextBox, Status code TextBlock/TextBox (read-only), Response body multiline TextBox (read-only). Match existing Margin `12` and horizontal stacks used by DNS and Disk Analyzer. No new styles.

`HttpClientToolModule`: id `http`, title `HTTP Client`, create view with `new WindowsHttpTransport()`.

Register `new HttpClientToolModule()` after `new DiskAnalyzerToolModule()` in `MainWindow.xaml.cs`. Add `using Toolkit.App.Tools.Http;`.

- [ ] **Step 3: Build and test**

Run: `dotnet build src/Toolkit.App/Toolkit.App.csproj`
Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, no skipped tests.

- [ ] **Step 4: Commit**

```powershell
$env:GIT_AUTHOR_NAME = "Mark Winther"
$env:GIT_AUTHOR_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
$env:GIT_COMMITTER_NAME = "Mark Winther"
$env:GIT_COMMITTER_EMAIL = "3792811+TheElderGeekNZ@users.noreply.github.com"
git add src/Toolkit.App/Tools/Http src/Toolkit.App/MainWindow.xaml.cs
git commit -m "feat: add the HTTP client view"
```

Do not stage the plan file.

---

### Task 3: Manual check

**Files:**
- Check the running app. Do not add a project or package.

- [ ] **Step 1: Run the suite**

Run: `dotnet test Toolkit.sln -v q`

Expected: PASS, with no skipped tests.

- [ ] **Step 2: Check the window**

Run `dotnet run --project src/Toolkit.App`. Drive the real window.

- Select HTTP Client.
- Enter `https://example.com`, leave method at GET, leave Content-Type and body empty, and Send.
- The status code is a 2xx value. The response body shows HTML or text from that host. The status line matches `{code} · {n} characters`.
- Close and reopen the tool (or restart the app) and confirm the URL is still `https://example.com`.
- Do not commit `toolkit-settings.json`.

- [ ] **Step 3: Commit only a fix**

If every check passed, do not create a commit.

If a check required a code fix, commit that fix with message `fix: correct the HTTP client manual check`.

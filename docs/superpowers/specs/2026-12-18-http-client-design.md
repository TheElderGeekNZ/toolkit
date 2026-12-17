# HTTP client

Date: 2026-12-18
Status: Draft

## Purpose

Add one tool that sends a single HTTP request and shows the status code and response body as text.

This is F015 from the backlog. The first version supports GET, POST, PUT, and DELETE, an optional request body, and an optional Content-Type. It is a light local panel, not a Postman replacement.

## Decisions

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

## Scope

In:

- Sidebar entry `http` / HTTP Client, after Disk Analyzer.
- URL, method (GET / POST / PUT / DELETE), optional Content-Type, optional body, Send, status code, response body text, and the status line.
- Remembering the last URL.
- A 30 second timeout, automatic redirects, and normal TLS verification.

Out:

- Custom headers other than Content-Type.
- Auth helpers, cookies, or certificate bypass.
- Request history beyond the last URL.
- Binary response handling or file download.
- A progress bar or cancel button for an in-flight request.
- A new package.
- The rest of the backlog.

## Components

`Toolkit.Core` adds:

```csharp
public enum HttpMethodKind { Get, Post, Put, Delete }

public sealed record HttpRequestDraft(
    string Url,
    HttpMethodKind Method,
    string? ContentType,
    string? Body);

public sealed record HttpResponseSnapshot(
    int StatusCode,
    string Body);

public interface IHttpTransport
{
    CoreResult<HttpResponseSnapshot> Send(HttpRequestDraft request, int timeoutMilliseconds);
}

public static class HttpClientService
{
    public static CoreResult<HttpResponseSnapshot> Send(
        IHttpTransport transport,
        HttpRequestDraft request);
}
```

`HttpClientService.Send` trims `request.Url`. When the trimmed URL is empty, it fails with `Enter a URL.` and does not call the transport. When the trimmed URL is not an absolute `http` or `https` URI, it fails with `Enter an http or https URL.` and does not call the transport.

For GET and DELETE, the draft passed to the transport has `ContentType` and `Body` as null, regardless of the caller's draft. For POST and PUT, `Body` is the caller's body or `""` when null, and `ContentType` is the trimmed Content-Type or null when that trim is empty.

`HttpClientService.Send` always passes `timeoutMilliseconds` as `30_000`.

`SettingsDocument` gains `LastHttpUrl`. It defaults to `""`. The JSON name is `lastHttpUrl`. A null loads as `""`.

`Toolkit.App` adds `WindowsHttpTransport`:

```csharp
public sealed class WindowsHttpTransport : IHttpTransport
{
    public CoreResult<HttpResponseSnapshot> Send(HttpRequestDraft request, int timeoutMilliseconds);
}
```

`Send` uses `HttpClient` with the given timeout, follows redirects, and uses the default certificate validation. It reads the response body as text. When the response declares a charset, that encoding is used; otherwise UTF-8 is used. Timeout becomes `The request timed out.` Certificate failures become `The certificate could not be verified.` Other send failures become `The request could not be completed.` Those failures do not escape `Send` as exceptions.

`Toolkit.App` also adds `HttpClientToolModule`, `HttpClientViewModel`, and `HttpClientView`. The module id is `http` and the title is `HTTP Client`. The view has the URL, a method control, Content-Type, body, Send, the status code, the response body, and the status line. Enter in the URL box runs Send.

The sidebar order is:

| Order | Title | Id |
| --- | --- | --- |
| 1 | Hash & Encoding | `hash-encoding` |
| 2 | Formatter | `formatter` |
| 3 | Subnet Calculator | `subnet` |
| 4 | Timestamp Converter | `timestamp` |
| 5 | Regex Tester | `regex` |
| 6 | Environment Variables | `environment` |
| 7 | DNS Lookup | `dns` |
| 8 | File Renamer | `rename` |
| 9 | Text Expander | `snippets` |
| 10 | Quick Notes | `notes` |
| 11 | Disk Analyzer | `disk` |
| 12 | HTTP Client | `http` |

## Data flow

Opening the tool restores the saved URL. Method is GET. Content-Type and body are empty. Status code and response body are empty. The status line is empty. Nothing is sent.

Changing the URL, method, Content-Type, or body does not clear a previous response by itself.

Send clears the status code, response body, and status line, then runs `HttpClientService.Send` through `WindowsHttpTransport` on a background thread. A busy flag ignores a second Send while one is in flight.

A successful send shows the status code as decimal digits with no extra text in the status-code field, shows the response body text, saves the trimmed URL to `LastHttpUrl`, and sets the status line to `{code} · {n} characters` where `{n}` is the character count of the body with no thousands separator. When the body has one character, the word is `character`. When it has any other count, the word is `characters`.

A failed send clears the status code and response body, shows the error on the status line, and does not change the saved URL.

A successful send that cannot be written still shows the response. The status becomes `Settings could not be saved.`

## Error handling

Expected failures return a `CoreResult` and do not throw. The window stays open. An exception that still escapes the background work is shown as that exception's message through the same post path DNS Lookup uses.

| Condition | Result |
| --- | --- |
| URL is empty after trim | `Enter a URL.` The transport is not called. |
| URL is not absolute `http` or `https` | `Enter an http or https URL.` The transport is not called. |
| The request times out | `The request timed out.` |
| The certificate cannot be verified | `The certificate could not be verified.` |
| Any other send failure | `The request could not be completed.` |
| Success with status code S and body length N | `{S} · {N} characters` (or `character` when N is 1). |
| Success that cannot be saved | `Settings could not be saved.` |

A 4xx or 5xx status uses the success status line above. It is not treated as a send failure.

## Testing

`tests/Toolkit.Core.Tests/HttpClientServiceTests.cs` covers `HttpClientService`. `tests/Toolkit.Core.Tests/SettingsDocumentTests.cs` covers `LastHttpUrl`. There is no app test project. The view model is not unit tested. Tests never call `WindowsHttpTransport`.

The fake transport records each draft and timeout it was asked to send, and returns a fixed result.

- `""` and `"   "` fail with `Enter a URL.` The transport is not called.
- `ftp://example.com`, `example.com`, and `/path` fail with `Enter an http or https URL.` The transport is not called.
- A trimmed `https://example.com` GET reaches the transport with timeout `30_000`.
- GET and DELETE drafts that include Content-Type and body reach the transport with both null.
- A POST with body `{"a":1}` and Content-Type `application/json` reaches the transport with those values.
- A PUT with a blank Content-Type reaches the transport with `ContentType` null and the body string.
- A transport failure surfaces that error text.
- A transport success of status `200` and body `ok` returns those values.
- `LastHttpUrl` round-trips. A null loads as `""`.

The view is checked by hand. Select HTTP Client. Enter `https://example.com`, leave method at GET, and Send. The status code is a 2xx value, the response body shows HTML or text from that host, and the status line matches the success form. Close and reopen the tool (or restart the app) and confirm the URL is still `https://example.com`. Do not commit `toolkit-settings.json`.

## Done when

- `dotnet test` passes.
- The manual view check above passes.

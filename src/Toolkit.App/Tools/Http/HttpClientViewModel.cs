using System.Globalization;
using System.Windows;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Http;

public sealed class HttpClientViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private readonly IHttpTransport _transport;
    private string _url;
    private string _selectedMethod = "GET";
    private string _contentType = "";
    private string _body = "";
    private string _statusCode = "";
    private string _responseBody = "";
    private int _busy;

    public HttpClientViewModel(SettingsDocument settings, ISettingsStore store, IHttpTransport transport)
    {
        _store = store;
        _transport = transport;
        _url = settings.LastHttpUrl;
        SendCommand = new RelayCommand(Send, OnError);
    }

    public IReadOnlyList<string> Methods { get; } = ["GET", "POST", "PUT", "DELETE"];

    public string Url { get => _url; set => Set(ref _url, value); }

    public string SelectedMethod
    {
        get => _selectedMethod;
        set
        {
            if (value is null)
                return;
            Set(ref _selectedMethod, value);
        }
    }

    public string ContentType { get => _contentType; set => Set(ref _contentType, value); }
    public string Body { get => _body; set => Set(ref _body, value); }
    public string StatusCode { get => _statusCode; private set => Set(ref _statusCode, value); }
    public string ResponseBody { get => _responseBody; private set => Set(ref _responseBody, value); }
    public ICommand SendCommand { get; }

    private void Send()
    {
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            return;

        StatusCode = "";
        ResponseBody = "";
        Status = "";

        var url = Url;
        var draft = new HttpRequestDraft(url, MapMethod(SelectedMethod), ContentType, Body);
        Task.Run(() =>
        {
            CoreResult<HttpResponseSnapshot> result;
            try
            {
                result = HttpClientService.Send(_transport, draft);
            }
            catch (Exception ex)
            {
                Post(() =>
                {
                    Status = ex.Message;
                    Interlocked.Exchange(ref _busy, 0);
                });
                return;
            }

            Post(() => Apply(url, result));
        });
    }

    private void Apply(string url, CoreResult<HttpResponseSnapshot> result)
    {
        try
        {
            if (!result.Ok)
            {
                StatusCode = "";
                ResponseBody = "";
                Status = result.Error!;
                return;
            }

            var snapshot = result.Value!;
            var body = snapshot.Body;
            StatusCode = snapshot.StatusCode.ToString(CultureInfo.InvariantCulture);
            ResponseBody = body;
            var trimmed = url.Trim();
            Url = trimmed;
            _store.Current.LastHttpUrl = trimmed;
            Status = SuccessStatus(snapshot.StatusCode, body);
            if (!_store.Save())
                Status = "Settings could not be saved.";
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private static HttpMethodKind MapMethod(string selected) => selected switch
    {
        "POST" => HttpMethodKind.Post,
        "PUT" => HttpMethodKind.Put,
        "DELETE" => HttpMethodKind.Delete,
        _ => HttpMethodKind.Get
    };

    private static string SuccessStatus(int code, string body)
    {
        var count = body.Length;
        var word = count == 1 ? "character" : "characters";
        return $"{code.ToString(CultureInfo.InvariantCulture)} · {count.ToString(CultureInfo.InvariantCulture)} {word}";
    }

    private static void Post(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
            action();
        else
            dispatcher.Invoke(action);
    }

    private void OnError(Exception ex) => Status = ex.Message;
}

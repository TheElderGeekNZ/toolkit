using System.Globalization;
using System.Windows;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Ping;

public sealed class PingViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private readonly IPingProbe _probe;
    private string _host;
    private IReadOnlyList<string> _rows = [];
    private int _busy;

    public PingViewModel(SettingsDocument settings, ISettingsStore store, IPingProbe probe)
    {
        _store = store;
        _probe = probe;
        _host = settings.LastPingHost;
        PingCommand = new RelayCommand(Ping, OnError);
        TraceCommand = new RelayCommand(Trace, OnError);
    }

    public string Host { get => _host; set => Set(ref _host, value); }
    public IReadOnlyList<string> Rows { get => _rows; private set => Set(ref _rows, value); }
    public ICommand PingCommand { get; }
    public ICommand TraceCommand { get; }

    private void Ping() => Run(trace: false);

    private void Trace() => Run(trace: true);

    private void Run(bool trace)
    {
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            return;

        Rows = [];
        Status = "";

        var host = Host;
        Task.Run(() =>
        {
            try
            {
                if (trace)
                {
                    var result = PingService.Trace(_probe, host);
                    Post(() => ApplyTrace(host, result));
                }
                else
                {
                    var result = PingService.Ping(_probe, host);
                    Post(() => ApplyPing(host, result));
                }
            }
            catch (Exception ex)
            {
                Post(() =>
                {
                    Status = ex.Message;
                    Interlocked.Exchange(ref _busy, 0);
                });
            }
        });
    }

    private void ApplyPing(string host, CoreResult<IReadOnlyList<PingEcho>> result)
    {
        try
        {
            if (!result.Ok)
            {
                Rows = [];
                Status = result.Error!;
                return;
            }

            Rows = result.Value!.Select(echo => echo.TimedOut
                ? "*"
                : $"{echo.Address}  {echo.RoundtripMilliseconds.ToString(CultureInfo.InvariantCulture)}").ToList();
            RememberHost(host);
            Status = "4 replies.";
            if (!_store.Save())
                Status = "Settings could not be saved.";
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private void ApplyTrace(string host, CoreResult<IReadOnlyList<TraceHop>> result)
    {
        try
        {
            if (!result.Ok)
            {
                Rows = [];
                Status = result.Error!;
                return;
            }

            var hops = result.Value!;
            Rows = hops.Select(hop => hop.TimedOut
                ? $"{hop.Hop.ToString(CultureInfo.InvariantCulture)}  *"
                : $"{hop.Hop.ToString(CultureInfo.InvariantCulture)}  {hop.Address}  {hop.RoundtripMilliseconds.ToString(CultureInfo.InvariantCulture)}").ToList();
            RememberHost(host);
            Status = TraceStatus(hops);
            if (!_store.Save())
                Status = "Settings could not be saved.";
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private void RememberHost(string host)
    {
        var trimmed = host.Trim();
        Host = trimmed;
        _store.Current.LastPingHost = trimmed;
    }

    private static string TraceStatus(IReadOnlyList<TraceHop> hops)
    {
        var last = hops[^1];
        if (!last.Reached)
            return "Stopped at 30 hops.";
        if (last.Hop == 1)
            return "Reached in 1 hop.";
        return $"Reached in {last.Hop.ToString(CultureInfo.InvariantCulture)} hops.";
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

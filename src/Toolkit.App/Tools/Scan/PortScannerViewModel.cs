using System.Globalization;
using System.Windows;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Scan;

public sealed class PortScannerViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private readonly IPortProbe _probe;
    private string _host;
    private string _startPort = "1";
    private string _endPort = "1024";
    private IReadOnlyList<string> _ports = [];
    private int _busy;

    public PortScannerViewModel(SettingsDocument settings, ISettingsStore store, IPortProbe probe)
    {
        _store = store;
        _probe = probe;
        _host = settings.LastScanHost;
        ScanCommand = new RelayCommand(Scan, OnError);
    }

    public string Host { get => _host; set => Set(ref _host, value); }
    public string StartPort { get => _startPort; set => Set(ref _startPort, value); }
    public string EndPort { get => _endPort; set => Set(ref _endPort, value); }
    public IReadOnlyList<string> Ports { get => _ports; private set => Set(ref _ports, value); }
    public ICommand ScanCommand { get; }

    private void Scan()
    {
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            return;

        Ports = [];
        Status = "";

        var host = Host;
        var startPort = StartPort;
        var endPort = EndPort;
        Task.Run(() =>
        {
            CoreResult<IReadOnlyList<int>> result;
            try
            {
                result = PortScanService.Scan(_probe, host, startPort, endPort);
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

            Post(() => Apply(host, result));
        });
    }

    private void Apply(string host, CoreResult<IReadOnlyList<int>> result)
    {
        try
        {
            if (!result.Ok)
            {
                Ports = [];
                Status = result.Error!;
                return;
            }

            var ports = result.Value!;
            Ports = ports.Select(port => port.ToString(CultureInfo.InvariantCulture)).ToList();
            var trimmed = host.Trim();
            Host = trimmed;
            _store.Current.LastScanHost = trimmed;
            Status = SuccessStatus(ports.Count);
            if (!_store.Save())
                Status = "Settings could not be saved.";
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private static string SuccessStatus(int count) => count switch
    {
        0 => "No open ports.",
        1 => "1 open port.",
        _ => $"{count.ToString(CultureInfo.InvariantCulture)} open ports."
    };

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

using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Connections;

public sealed class ConnectionViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private readonly IConnectionSource _source;
    private readonly DispatcherTimer _timer;
    private IReadOnlyList<ConnectionEntry> _all = [];
    private IReadOnlyList<ConnectionEntry> _rows = [];
    private ConnectionEntry? _selectedRow;
    private string _filter;
    private int _busy;
    private int _generation;

    public ConnectionViewModel(SettingsDocument settings, ISettingsStore store, IConnectionSource source)
    {
        _store = store;
        _source = source;
        _filter = settings.LastConnectionFilter;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Refresh();
    }

    public string Filter
    {
        get => _filter;
        set
        {
            if (!Set(ref _filter, value))
                return;
            ShowFiltered();
            RememberFilter();
        }
    }

    public IReadOnlyList<ConnectionEntry> Rows { get => _rows; private set => Set(ref _rows, value); }
    public ConnectionEntry? SelectedRow { get => _selectedRow; set => Set(ref _selectedRow, value); }

    public void Start()
    {
        if (_timer.IsEnabled)
            return;
        Refresh();
        _timer.Start();
    }

    public void Stop()
    {
        _timer.Stop();
        Interlocked.Increment(ref _generation);
        Interlocked.Exchange(ref _busy, 0);
    }

    private void Refresh()
    {
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            return;

        var generation = _generation;
        Task.Run(() =>
        {
            CoreResult<IReadOnlyList<ConnectionEntry>> result;
            try
            {
                result = ConnectionService.List(_source);
            }
            catch (Exception ex)
            {
                Post(() =>
                {
                    if (generation != _generation)
                        return;
                    Status = ex.Message;
                    Interlocked.Exchange(ref _busy, 0);
                });
                return;
            }

            Post(() =>
            {
                if (generation != _generation)
                    return;
                Apply(result);
                Interlocked.Exchange(ref _busy, 0);
            });
        });
    }

    private void Apply(CoreResult<IReadOnlyList<ConnectionEntry>> result)
    {
        if (!result.Ok || result.Value is null)
        {
            Status = result.Error ?? "The connection list could not be read.";
            return;
        }

        _all = result.Value;
        ShowFiltered();
    }

    private void ShowFiltered()
    {
        var selected = SelectedRow;
        var visible = ConnectionService.Filter(_all, Filter);
        Rows = visible;
        SelectedRow = selected is null
            ? null
            : visible.FirstOrDefault(row =>
                row.Protocol == selected.Protocol &&
                row.Pid == selected.Pid &&
                row.Local == selected.Local &&
                row.Remote == selected.Remote &&
                row.State == selected.State);
        Status = $"{visible.Count.ToString(CultureInfo.InvariantCulture)} sockets.";
    }

    private void RememberFilter()
    {
        _store.Current.LastConnectionFilter = Filter;
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }

    private static void Post(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
            action();
        else
            dispatcher.Invoke(action);
    }
}

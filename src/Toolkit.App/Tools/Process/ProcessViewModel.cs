using System.Globalization;
using System.Windows;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Process;

public sealed class ProcessViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private readonly IProcessSource _source;
    private IReadOnlyList<ProcessEntry> _all = [];
    private IReadOnlyList<ProcessRow> _rows = [];
    private ProcessRow? _selectedRow;
    private string _filter;
    private int _busy;
    private bool _listFailed;

    public ProcessViewModel(SettingsDocument settings, ISettingsStore store, IProcessSource source)
    {
        _store = store;
        _source = source;
        _filter = settings.LastProcessFilter;
        RefreshCommand = new RelayCommand(Refresh, OnError);
        EndCommand = new RelayCommand(End, OnError);
        Refresh();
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

    public IReadOnlyList<ProcessRow> Rows { get => _rows; private set => Set(ref _rows, value); }
    public ProcessRow? SelectedRow { get => _selectedRow; set => Set(ref _selectedRow, value); }
    public ICommand RefreshCommand { get; }
    public ICommand EndCommand { get; }

    private void Refresh()
    {
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            return;

        Status = "";
        Task.Run(() =>
        {
            CoreResult<IReadOnlyList<ProcessEntry>> result;
            try
            {
                result = ProcessService.List(_source);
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

            Post(() => ApplyList(result, endedStatus: null));
        });
    }

    private void End()
    {
        var selected = SelectedRow;
        if (selected is null)
        {
            Status = "Select a process.";
            return;
        }

        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            return;

        var name = selected.Name;
        var pid = selected.Pid;
        MessageBoxResult answer;
        try
        {
            answer = MessageBox.Show(
                $"End {name} ({pid.ToString(CultureInfo.InvariantCulture)})?",
                "Process Manager",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
        }
        catch
        {
            Interlocked.Exchange(ref _busy, 0);
            throw;
        }

        if (answer != MessageBoxResult.Yes)
        {
            Interlocked.Exchange(ref _busy, 0);
            return;
        }

        Task.Run(() =>
        {
            CoreResult<bool> endResult;
            try
            {
                endResult = ProcessService.End(_source, pid, System.Environment.ProcessId);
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

            if (!endResult.Ok)
            {
                Post(() =>
                {
                    try
                    {
                        Status = endResult.Error!;
                    }
                    finally
                    {
                        Interlocked.Exchange(ref _busy, 0);
                    }
                });
                return;
            }

            CoreResult<IReadOnlyList<ProcessEntry>> listResult;
            try
            {
                listResult = ProcessService.List(_source);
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

            Post(() => ApplyList(listResult, endedStatus: $"Ended {name} ({pid.ToString(CultureInfo.InvariantCulture)})."));
        });
    }

    private void ApplyList(CoreResult<IReadOnlyList<ProcessEntry>> result, string? endedStatus)
    {
        try
        {
            if (!result.Ok)
            {
                _all = [];
                Rows = [];
                SelectedRow = null;
                _listFailed = true;
                Status = result.Error!;
                return;
            }

            _listFailed = false;
            _all = result.Value!;
            ShowFiltered();
            if (endedStatus is not null)
                Status = endedStatus;
            RememberFilter();
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private void ShowFiltered()
    {
        var visible = ProcessService.Filter(_all, Filter);
        Rows = visible.Select(ToRow).ToList();
        SelectedRow = null;
        if (_listFailed)
        {
            Status = "The process list could not be read.";
            return;
        }

        Status = $"{visible.Count.ToString(CultureInfo.InvariantCulture)} processes.";
    }

    private void RememberFilter()
    {
        _store.Current.LastProcessFilter = Filter;
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }

    private static ProcessRow ToRow(ProcessEntry entry)
    {
        var pid = entry.Pid.ToString(CultureInfo.InvariantCulture);
        var megabytes = (entry.WorkingSetBytes / (1024 * 1024)).ToString(CultureInfo.InvariantCulture);
        return new ProcessRow(entry.Name, entry.Pid, $"{entry.Name}  {pid}  {megabytes} MB");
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

public sealed record ProcessRow(string Name, int Pid, string Text)
{
    public override string ToString() => Text;
}

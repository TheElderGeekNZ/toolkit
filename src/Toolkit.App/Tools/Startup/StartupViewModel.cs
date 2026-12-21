using System.Globalization;
using System.Windows;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Startup;

public sealed record StartupRow(StartupEntry Entry, string Text)
{
    public override string ToString() => Text;
}

public sealed record ServiceRow(ServiceEntry Entry, string Text)
{
    public override string ToString() => Text;
}

public sealed class StartupViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private readonly IStartupSource _startup;
    private readonly IServiceSource _services;
    private IReadOnlyList<StartupEntry> _startupAll = [];
    private IReadOnlyList<ServiceEntry> _serviceAll = [];
    private IReadOnlyList<StartupRow> _startupRows = [];
    private IReadOnlyList<ServiceRow> _serviceRows = [];
    private StartupRow? _selectedStartup;
    private ServiceRow? _selectedService;
    private string _filter;
    private int _busy;
    private bool _startupFailed;
    private bool _serviceFailed;

    public StartupViewModel(
        SettingsDocument settings,
        ISettingsStore store,
        IStartupSource startup,
        IServiceSource services)
    {
        _store = store;
        _startup = startup;
        _services = services;
        _filter = settings.LastStartupFilter;
        RefreshCommand = new RelayCommand(Refresh, OnError);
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

    public IReadOnlyList<StartupRow> StartupRows { get => _startupRows; private set => Set(ref _startupRows, value); }
    public IReadOnlyList<ServiceRow> ServiceRows { get => _serviceRows; private set => Set(ref _serviceRows, value); }
    public StartupRow? SelectedStartup { get => _selectedStartup; set => Set(ref _selectedStartup, value); }
    public ServiceRow? SelectedService { get => _selectedService; set => Set(ref _selectedService, value); }
    public ICommand RefreshCommand { get; }

    public void EnableStartup() => ChangeStartup(enable: true);
    public void DisableStartup() => ChangeStartup(enable: false);
    public void EnableService() => ChangeService(enable: true);
    public void DisableService() => ChangeService(enable: false);

    private void Refresh()
    {
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            return;

        Status = "";
        LoadBoth(doneStatus: null);
    }

    private void ChangeStartup(bool enable)
    {
        var selected = SelectedStartup;
        if (selected is null)
        {
            Status = "Select an item.";
            return;
        }

        if (enable && selected.Entry.Enabled)
        {
            Status = "Already enabled.";
            return;
        }

        if (!enable && !selected.Entry.Enabled)
        {
            Status = "Already disabled.";
            return;
        }

        if (!Confirm(enable))
            return;

        var entry = selected.Entry;
        Task.Run(() =>
        {
            CoreResult<bool> changed;
            try
            {
                changed = enable
                    ? StartupService.EnableStartup(_startup, entry)
                    : StartupService.DisableStartup(_startup, entry);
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

            if (!changed.Ok)
            {
                Post(() =>
                {
                    try
                    {
                        Status = changed.Error!;
                    }
                    finally
                    {
                        Interlocked.Exchange(ref _busy, 0);
                    }
                });
                return;
            }

            LoadBoth(enable ? "Enabled." : "Disabled.");
        });
    }

    private void ChangeService(bool enable)
    {
        var selected = SelectedService;
        if (selected is null)
        {
            Status = "Select an item.";
            return;
        }

        if (enable && selected.Entry.Enabled)
        {
            Status = "Already enabled.";
            return;
        }

        if (!enable && !selected.Entry.Enabled)
        {
            Status = "Already disabled.";
            return;
        }

        if (!Confirm(enable))
            return;

        var entry = selected.Entry;
        Task.Run(() =>
        {
            CoreResult<bool> changed;
            try
            {
                changed = enable
                    ? StartupService.EnableService(_services, entry)
                    : StartupService.DisableService(_services, entry);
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

            if (!changed.Ok)
            {
                Post(() =>
                {
                    try
                    {
                        Status = changed.Error!;
                    }
                    finally
                    {
                        Interlocked.Exchange(ref _busy, 0);
                    }
                });
                return;
            }

            LoadBoth(enable ? "Enabled." : "Disabled.");
        });
    }

    private bool Confirm(bool enable)
    {
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            return false;

        MessageBoxResult answer;
        try
        {
            answer = MessageBox.Show(
                enable ? "Enable this item?" : "Disable this item?",
                "Startup and Services",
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
            return false;
        }

        return true;
    }

    private void LoadBoth(string? doneStatus)
    {
        Task.Run(() =>
        {
            CoreResult<IReadOnlyList<StartupEntry>> startupResult;
            CoreResult<IReadOnlyList<ServiceEntry>> serviceResult;
            try
            {
                startupResult = StartupService.ListStartup(_startup);
                serviceResult = StartupService.ListServices(_services);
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

            Post(() => ApplyLists(startupResult, serviceResult, doneStatus));
        });
    }

    private void ApplyLists(
        CoreResult<IReadOnlyList<StartupEntry>> startupResult,
        CoreResult<IReadOnlyList<ServiceEntry>> serviceResult,
        string? doneStatus)
    {
        try
        {
            _startupFailed = !startupResult.Ok;
            _serviceFailed = !serviceResult.Ok;
            _startupAll = startupResult.Ok ? startupResult.Value! : [];
            _serviceAll = serviceResult.Ok ? serviceResult.Value! : [];
            ShowFiltered();
            if (!_startupFailed && !_serviceFailed)
            {
                if (doneStatus is not null)
                    Status = doneStatus;
                RememberFilter();
            }
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private void ShowFiltered()
    {
        var startup = StartupService.FilterStartup(_startupAll, Filter);
        var services = StartupService.FilterServices(_serviceAll, Filter);
        StartupRows = startup.Select(ToStartupRow).ToList();
        ServiceRows = services.Select(ToServiceRow).ToList();
        SelectedStartup = null;
        SelectedService = null;
        if (_startupFailed && _serviceFailed)
        {
            Status = "The startup list could not be read. The service list could not be read.";
            return;
        }

        if (_startupFailed)
        {
            Status = "The startup list could not be read.";
            return;
        }

        if (_serviceFailed)
        {
            Status = "The service list could not be read.";
            return;
        }

        Status = $"{startup.Count.ToString(CultureInfo.InvariantCulture)} startup items, {services.Count.ToString(CultureInfo.InvariantCulture)} services.";
    }

    private void RememberFilter()
    {
        _store.Current.LastStartupFilter = Filter;
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }

    private static StartupRow ToStartupRow(StartupEntry entry)
    {
        var state = entry.Enabled ? "Enabled" : "Disabled";
        return new StartupRow(entry, $"{entry.Name}  {entry.Place}  {entry.Command}  {state}");
    }

    private static ServiceRow ToServiceRow(ServiceEntry entry)
    {
        var state = entry.Enabled ? "Enabled" : "Disabled";
        return new ServiceRow(entry, $"{entry.DisplayName}  {entry.ServiceName}  {entry.StartType}  {state}");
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

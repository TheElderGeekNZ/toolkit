using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Environment;

public sealed class EnvironmentViewModel : ViewModelBase
{
    private readonly EnvironmentService _service;
    private IReadOnlyList<EnvVariable> _user = [];
    private IReadOnlyList<EnvVariable> _process = [];
    private IReadOnlyList<EnvVariable> _userRows = [];
    private IReadOnlyList<EnvVariable> _processRows = [];
    private string _filter = "";
    private string _name = "";
    private string _value = "";
    private string? _rememberedName;
    private EnvVariable? _selectedUser;
    private bool _selectingStoredRow;

    public EnvironmentViewModel(EnvironmentService service)
    {
        _service = service;
        AddCommand = new RelayCommand(Add, OnError);
        SaveCommand = new RelayCommand(Save, OnError);
        RefreshCommand = new RelayCommand(Refresh, OnError);
        var result = _service.Load();
        if (!result.Ok)
        {
            ClearLists();
            Status = result.Error!;
            return;
        }

        Show(result.Value!);
    }

    public string FilterText
    {
        get => _filter;
        set
        {
            if (Set(ref _filter, value))
                ShowFiltered();
        }
    }

    public IReadOnlyList<EnvVariable> UserRows
    {
        get => _userRows;
        private set => Set(ref _userRows, value);
    }

    public IReadOnlyList<EnvVariable> ProcessRows
    {
        get => _processRows;
        private set => Set(ref _processRows, value);
    }

    public EnvVariable? SelectedUser
    {
        get => _selectedUser;
        set
        {
            if (!Set(ref _selectedUser, value))
                return;
            if (_selectingStoredRow || value is null)
                return;
            Name = value.Name;
            Value = value.Value;
            RememberedName = value.Name;
        }
    }

    public string Name { get => _name; set => Set(ref _name, value); }
    public string Value { get => _value; set => Set(ref _value, value); }
    public string? RememberedName { get => _rememberedName; private set => _rememberedName = value; }
    public ICommand AddCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand RefreshCommand { get; }

    public void Delete()
    {
        if (string.IsNullOrEmpty(RememberedName))
        {
            Status = "Select a variable.";
            return;
        }

        var result = _service.DeleteUser(RememberedName);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        Show(result.Value!);
        Name = "";
        Value = "";
        RememberedName = null;
        SelectStored(null);
        Status = "Deleted.";
    }

    private void Add()
    {
        Name = "";
        Value = "";
        RememberedName = null;
        SelectStored(null);
    }

    private void Save()
    {
        var result = _service.SaveUser(Name, Value, RememberedName);
        if (!result.Ok)
        {
            var reload = _service.Load();
            if (!reload.Ok)
            {
                ClearLists();
                Status = reload.Error!;
                return;
            }

            Show(reload.Value!);
            SelectStored(RememberedName);
            Status = result.Error!;
            return;
        }

        Show(result.Value!);
        var stored = result.Value!.User.First(variable =>
            string.Equals(variable.Name, Name.Trim(), StringComparison.OrdinalIgnoreCase));
        Name = stored.Name;
        Value = stored.Value;
        RememberedName = stored.Name;
        SelectStored(stored.Name);
        Status = "Saved.";
    }

    private void Refresh()
    {
        var result = _service.Load();
        if (!result.Ok)
        {
            ClearLists();
            Status = result.Error!;
            return;
        }

        Show(result.Value!);
        SelectStored(RememberedName);
        Status = "";
    }

    private void Show(EnvSnapshot snapshot)
    {
        _user = snapshot.User;
        _process = snapshot.Process;
        ShowFiltered();
    }

    private void ShowFiltered()
    {
        UserRows = EnvironmentService.Filter(_user, _filter);
        ProcessRows = EnvironmentService.Filter(_process, _filter);
    }

    private void ClearLists()
    {
        _user = [];
        _process = [];
        UserRows = [];
        ProcessRows = [];
    }

    private void SelectStored(string? name)
    {
        var row = name is null
            ? null
            : UserRows.FirstOrDefault(variable => string.Equals(variable.Name, name, StringComparison.Ordinal));
        _selectingStoredRow = true;
        try
        {
            if (row is not null && EqualityComparer<EnvVariable>.Default.Equals(_selectedUser, row))
                SelectedUser = null;
            SelectedUser = row;
        }
        finally
        {
            _selectingStoredRow = false;
        }
    }

    private void OnError(Exception ex) => Status = ex.Message;
}

using System.Collections.ObjectModel;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.WindowLayout;

public sealed class WindowLayoutViewModel : ViewModelBase
{
    private readonly SettingsDocument _settings;
    private readonly ISettingsStore _store;
    private readonly IWindowSource _source;
    private string _name = "";
    private Toolkit.Core.WindowLayout? _selectedLayout;

    public WindowLayoutViewModel(SettingsDocument settings, ISettingsStore store, IWindowSource source)
    {
        _settings = settings;
        _store = store;
        _source = source;
        Windows = [];
        Layouts = new ObservableCollection<Toolkit.Core.WindowLayout>(settings.WindowLayouts);
        RefreshCommand = new RelayCommand(Refresh, OnError);
        SaveCommand = new RelayCommand(Save, OnError);
        RestoreCommand = new RelayCommand(Restore, OnError);
        DeleteCommand = new RelayCommand(Delete, OnError);
        Refresh();
    }

    public ObservableCollection<WindowLayoutRow> Windows { get; }
    public ObservableCollection<Toolkit.Core.WindowLayout> Layouts { get; }
    public string Name { get => _name; set => Set(ref _name, value); }
    public Toolkit.Core.WindowLayout? SelectedLayout { get => _selectedLayout; set => Set(ref _selectedLayout, value); }
    public ICommand RefreshCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand RestoreCommand { get; }
    public ICommand DeleteCommand { get; }

    private void Refresh()
    {
        var listed = _source.List();
        if (!listed.Ok)
        {
            Status = listed.Error!;
            return;
        }

        Windows.Clear();
        foreach (var window in listed.Value!)
            Windows.Add(new WindowLayoutRow(window));
        Status = "";
    }

    private void Save()
    {
        var normalized = WindowLayoutService.NormalizeName(Name);
        if (!normalized.Ok)
        {
            Status = normalized.Error!;
            return;
        }

        var windows = new List<SavedWindow>();
        foreach (var row in Windows)
        {
            if (!row.Selected)
                continue;
            windows.Add(new SavedWindow
            {
                ProcessName = row.Snapshot.ProcessName,
                Title = row.Snapshot.Title,
                Left = row.Snapshot.Left,
                Top = row.Snapshot.Top,
                Width = row.Snapshot.Width,
                Height = row.Snapshot.Height
            });
        }

        if (windows.Count == 0)
        {
            Status = "Select at least one window.";
            return;
        }

        var savedLayouts = WindowLayoutService.Save(_settings.WindowLayouts, normalized.Value!, windows);
        ReplaceLayouts(savedLayouts);
        Status = _store.Save() ? "" : "Settings could not be saved.";
    }

    private void Restore()
    {
        if (SelectedLayout is null)
        {
            Status = "Select a layout.";
            return;
        }

        var listed = _source.List();
        if (!listed.Ok)
        {
            Status = listed.Error!;
            return;
        }

        var screens = _source.Screens();
        if (!screens.Ok)
        {
            Status = "The windows could not be moved.";
            return;
        }

        foreach (var saved in SelectedLayout.Windows)
        {
            var match = WindowLayoutService.Match(saved, listed.Value!);
            if (match is null || match.Maximized || match.Minimized)
                continue;
            var bounds = WindowLayoutService.Clamp(
                new ScreenRect(saved.Left, saved.Top, saved.Width, saved.Height),
                screens.Value!);
            var moved = _source.Move(match, bounds);
            if (!moved.Ok)
            {
                Status = moved.Error!;
                return;
            }
        }

        Status = "";
        Refresh();
    }

    private void Delete()
    {
        if (SelectedLayout is null)
        {
            Status = "Select a layout.";
            return;
        }

        var remaining = WindowLayoutService.Delete(_settings.WindowLayouts, SelectedLayout.Name);
        ReplaceLayouts(remaining);
        SelectedLayout = null;
        Status = _store.Save() ? "" : "Settings could not be saved.";
    }

    private void ReplaceLayouts(IReadOnlyList<Toolkit.Core.WindowLayout> layouts)
    {
        _settings.WindowLayouts = layouts.ToList();
        Layouts.Clear();
        foreach (var layout in layouts)
            Layouts.Add(layout);
    }

    private void OnError(Exception ex) => Status = ex.Message;
}
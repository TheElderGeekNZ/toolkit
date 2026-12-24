using System.Collections.ObjectModel;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Registry;

public sealed class RegistryViewModel : ViewModelBase
{
    private readonly SettingsDocument _settings;
    private readonly ISettingsStore _store;
    private readonly IRegistrySource _source;
    private RegistryKeyContents? _open;
    private string _path = "";
    private string _search = "";
    private RegistryMatch? _selectedMatch;
    private bool _opening;

    public RegistryViewModel(SettingsDocument settings, ISettingsStore store, IRegistrySource source)
    {
        _settings = settings;
        _store = store;
        _source = source;
        Roots =
        [
            new RegistryNode("HKEY_CURRENT_USER", "HKEY_CURRENT_USER"),
            new RegistryNode("HKEY_LOCAL_MACHINE", "HKEY_LOCAL_MACHINE")
        ];
        Matches = [];
        GoCommand = new RelayCommand(Go, OnError);
        RefreshCommand = new RelayCommand(Refresh, OnError);
        var start = settings.LastRegistryPath.Length == 0 ? "HKEY_CURRENT_USER" : settings.LastRegistryPath;
        if (!OpenPath(start, false) && start != "HKEY_CURRENT_USER")
            OpenPath("HKEY_CURRENT_USER", false);
    }

    public ObservableCollection<RegistryNode> Roots { get; }
    public ObservableCollection<RegistryMatch> Matches { get; }
    public string Path { get => _path; set => Set(ref _path, value); }
    public ICommand GoCommand { get; }
    public ICommand RefreshCommand { get; }

    public string Search
    {
        get => _search;
        set
        {
            if (Set(ref _search, value))
                ApplySearch();
        }
    }

    public RegistryMatch? SelectedMatch
    {
        get => _selectedMatch;
        set
        {
            if (!Set(ref _selectedMatch, value) || value is null || _opening)
                return;
            if (value.Kind == "Key" && _open is not null)
                OpenPath(_open.Path + "\\" + value.Name, true);
        }
    }

    public void SelectNode(RegistryNode node)
    {
        if (_open is not null && node.Path.Equals(_open.Path, StringComparison.OrdinalIgnoreCase))
            return;
        OpenPath(node.Path, true);
    }

    public void ExpandNode(RegistryNode node)
    {
        if (node.ChildrenLoaded)
            return;
        var listed = _source.ListChildren(node.Path);
        node.Children.Clear();
        node.ChildrenLoaded = true;
        if (!listed.Ok)
        {
            Status = listed.Error!;
            return;
        }

        foreach (var child in listed.Value!)
            node.Children.Add(new RegistryNode(child, node.Path + "\\" + child));
    }

    public void SavePath()
    {
        if (_open is null)
            return;
        _settings.LastRegistryPath = _open.Path;
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }

    private void Go() => OpenPath(Path, true);

    private void Refresh()
    {
        if (_open is null)
            return;
        OpenPath(_open.Path, true);
    }

    private bool OpenPath(string path, bool save)
    {
        var parsed = RegistryService.ParsePath(path);
        if (!parsed.Ok)
        {
            Status = parsed.Error!;
            return false;
        }

        var read = _source.Read(parsed.Value!.FullPath);
        if (!read.Ok)
        {
            Status = read.Error!;
            return false;
        }

        _opening = true;
        _open = read.Value!;
        Path = _open.Path;
        ApplySearch();
        Reveal(_open.Path);
        Status = "";
        _opening = false;
        if (save)
            SavePath();
        return true;
    }

    private void ApplySearch()
    {
        Matches.Clear();
        if (_open is null)
            return;
        foreach (var match in RegistryService.Search(_open, Search))
            Matches.Add(match);
    }

    private void Reveal(string path)
    {
        var parts = path.Split('\\');
        RegistryNode? node = null;
        foreach (var root in Roots)
        {
            if (root.Name == parts[0])
            {
                node = root;
                break;
            }
        }

        if (node is null)
            return;
        var current = node.Path;
        node.IsExpanded = true;
        ExpandNode(node);
        for (var i = 1; i < parts.Length; i++)
        {
            current += "\\" + parts[i];
            RegistryNode? next = null;
            foreach (var child in node.Children)
            {
                if (child.Name.Equals(parts[i], StringComparison.OrdinalIgnoreCase))
                {
                    next = child;
                    break;
                }
            }

            if (next is null)
                return;
            node = next;
            node.IsExpanded = true;
            ExpandNode(node);
        }

        node.IsSelected = true;
    }

    private void OnError(Exception ex) => Status = ex.Message;
}

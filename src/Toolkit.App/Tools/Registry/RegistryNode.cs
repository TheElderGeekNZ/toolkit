using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Toolkit.App.Tools.Registry;

public sealed class RegistryNode : INotifyPropertyChanged
{
    private bool _isExpanded;
    private bool _isSelected;

    public RegistryNode(string name, string path)
    {
        Name = name;
        Path = path;
        Children = [];
        if (path.Length != 0)
            Children.Add(new RegistryNode("", ""));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name { get; }
    public string Path { get; }
    public ObservableCollection<RegistryNode> Children { get; }
    public bool ChildrenLoaded { get; set; }

    public bool IsExpanded
    {
        get => _isExpanded;
        set => Set(ref _isExpanded, value);
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => Set(ref _isSelected, value);
    }

    private void Set(ref bool field, bool value, [CallerMemberName] string? name = null)
    {
        if (field == value)
            return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

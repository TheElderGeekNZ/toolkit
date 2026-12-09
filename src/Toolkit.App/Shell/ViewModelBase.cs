using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Toolkit.App.Shell;

public abstract class ViewModelBase : INotifyPropertyChanged
{
    private string _status = "";

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Status
    {
        get => _status;
        set => Set(ref _status, value);
    }

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }
}

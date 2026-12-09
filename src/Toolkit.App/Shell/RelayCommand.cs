using System.Windows.Input;

namespace Toolkit.App.Shell;

public sealed class RelayCommand : ICommand
{
    private readonly Action _execute;
    private readonly Action<Exception> _onError;

    public RelayCommand(Action execute, Action<Exception> onError)
    {
        _execute = execute;
        _onError = onError;
    }

    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter)
    {
        try
        {
            _execute();
        }
        catch (Exception ex)
        {
            _onError(ex);
        }
    }
}

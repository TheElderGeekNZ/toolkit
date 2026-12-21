using System.Globalization;
using System.Windows;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Timestamp;

public sealed class TimestampViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private string _input;
    private string _unixSeconds = "";
    private string _unixMilliseconds = "";
    private string _isoUtc = "";
    private string _isoLocal = "";

    public TimestampViewModel(SettingsDocument settings, ISettingsStore store)
    {
        _store = store;
        _input = settings.LastTimestamp;
        ConvertCommand = new RelayCommand(Convert, OnError);
        NowCommand = new RelayCommand(ShowNow, OnError);
        CopyCommand = new RelayCommand(CopySelected, OnError);
    }

    public string Input { get => _input; set => Set(ref _input, value); }
    public string UnixSeconds { get => _unixSeconds; private set => Set(ref _unixSeconds, value); }
    public string UnixMilliseconds { get => _unixMilliseconds; private set => Set(ref _unixMilliseconds, value); }
    public string IsoUtc { get => _isoUtc; private set => Set(ref _isoUtc, value); }
    public string IsoLocal { get => _isoLocal; private set => Set(ref _isoLocal, value); }
    public string? SelectedCopyText { get; set; }
    public ICommand ConvertCommand { get; }
    public ICommand NowCommand { get; }
    public ICommand CopyCommand { get; }

    private void Convert()
    {
        var result = TimestampService.Convert(Input);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        Show(result.Value!);
        _store.Current.LastTimestamp = Input.Trim();
        Status = _store.Save() ? "Converted." : "Settings could not be saved.";
    }

    private void ShowNow()
    {
        var set = TimestampService.Now();
        Input = set.IsoUtc;
        Show(set);
        _store.Current.LastTimestamp = set.IsoUtc;
        Status = _store.Save() ? "Converted." : "Settings could not be saved.";
    }

    private void Show(TimestampSet set)
    {
        UnixSeconds = set.UnixSeconds.ToString(CultureInfo.InvariantCulture);
        UnixMilliseconds = set.UnixMilliseconds.ToString(CultureInfo.InvariantCulture);
        IsoUtc = set.IsoUtc;
        IsoLocal = set.IsoLocal;
    }

    private void CopySelected()
    {
        try
        {
            if (string.IsNullOrEmpty(SelectedCopyText))
                return;
            System.Windows.Clipboard.SetText(SelectedCopyText);
            Status = "Copied.";
        }
        catch (Exception)
        {
            Status = "Could not copy.";
        }
    }

    private void OnError(Exception ex) => Status = ex.Message;
}

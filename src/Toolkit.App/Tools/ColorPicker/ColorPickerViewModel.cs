using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Media;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.ColorPicker;

public sealed class ColorPickerViewModel : ViewModelBase
{
    private readonly SettingsDocument _settings;
    private readonly ISettingsStore _store;
    private readonly IScreenColorSource _source;
    private ColorValue _current;
    private string _input = "";
    private string _hex = "";
    private string _rgbText = "";
    private string _hslText = "";
    private Brush _swatch = Brushes.Black;

    public ColorPickerViewModel(SettingsDocument settings, ISettingsStore store, IScreenColorSource source)
    {
        _settings = settings;
        _store = store;
        _source = source;
        History = new ObservableCollection<string>(settings.ColorHistory);
        _current = History.Count > 0 && ColorService.Parse(History[0]) is { Ok: true, Value: { } first }
            ? first
            : ColorService.FromRgb(0, 0, 0);
        Show(_current, writeInput: false);
        PickCommand = new RelayCommand(Pick, OnError);
        ApplyCommand = new RelayCommand(Apply, OnError);
        CopyHexCommand = new RelayCommand(() => Copy(Hex), OnError);
        CopyRgbCommand = new RelayCommand(() => Copy(RgbText), OnError);
        CopyHslCommand = new RelayCommand(() => Copy(HslText), OnError);
    }

    public ObservableCollection<string> History { get; }
    public string Input { get => _input; set => Set(ref _input, value); }
    public string Hex { get => _hex; private set => Set(ref _hex, value); }
    public string RgbText { get => _rgbText; private set => Set(ref _rgbText, value); }
    public string HslText { get => _hslText; private set => Set(ref _hslText, value); }
    public Brush Swatch { get => _swatch; private set => Set(ref _swatch, value); }
    public ICommand PickCommand { get; }
    public ICommand ApplyCommand { get; }
    public ICommand CopyHexCommand { get; }
    public ICommand CopyRgbCommand { get; }
    public ICommand CopyHslCommand { get; }

    public void SelectHistory(string hex)
    {
        var parsed = ColorService.Parse(hex);
        if (!parsed.Ok)
            return;
        Accept(parsed.Value!);
    }

    private void Pick()
    {
        var picked = _source.Pick();
        if (!picked.Ok)
        {
            if (picked.Error != "The pick was canceled.")
                Status = picked.Error!;
            return;
        }

        Accept(picked.Value!);
    }

    private void Apply()
    {
        var parsed = ColorService.Parse(Input);
        if (!parsed.Ok)
        {
            Status = parsed.Error!;
            return;
        }

        Accept(parsed.Value!);
    }

    private void Accept(ColorValue color)
    {
        _current = color;
        Show(color, writeInput: true);
        var remembered = ColorService.Remember(_settings.ColorHistory, color.Hex);
        _settings.ColorHistory = remembered.ToList();
        History.Clear();
        foreach (var item in remembered)
            History.Add(item);
        var saved = _store.Save();
        if (!CopyHex())
            return;
        Status = saved ? "" : "Settings could not be saved.";
    }

    private void Show(ColorValue color, bool writeInput)
    {
        Hex = color.Hex;
        RgbText = color.RgbText;
        HslText = color.HslText;
        Swatch = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
        if (writeInput)
            Input = color.Hex;
    }

    private bool CopyHex() => Copy(Hex);

    private bool Copy(string text)
    {
        try
        {
            System.Windows.Clipboard.SetText(text);
            return true;
        }
        catch (Exception)
        {
            Status = "The color could not be copied.";
            return false;
        }
    }

    private void OnError(Exception ex) => Status = ex.Message;
}

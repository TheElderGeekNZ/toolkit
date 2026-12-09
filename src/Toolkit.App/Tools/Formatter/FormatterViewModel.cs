using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Formatter;

public sealed class FormatterViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private int _indentSize;
    private string _sourceText = "";
    private string _resultText = "";

    public FormatterViewModel(SettingsDocument settings, ISettingsStore store)
    {
        _store = store;
        _indentSize = settings.IndentSize is 2 or 4 ? settings.IndentSize : 2;
        SourceFormat = DocumentFormat.Json;
        TargetFormat = DocumentFormat.Json;
        FormatCommand = new RelayCommand(() => Run(FormatterService.Format(SourceText, SourceFormat, IndentSize), "Formatted.", writeResult: true), OnError);
        MinifyCommand = new RelayCommand(() => Run(FormatterService.Minify(SourceText, SourceFormat), "Minified.", writeResult: true), OnError);
        ValidateCommand = new RelayCommand(Validate, OnError);
        ConvertCommand = new RelayCommand(() => Run(FormatterService.Convert(SourceText, SourceFormat, TargetFormat, IndentSize), "Converted.", writeResult: true), OnError);
    }

    public DocumentFormat[] Formats { get; } = [DocumentFormat.Json, DocumentFormat.Xml, DocumentFormat.Yaml];
    public int[] IndentChoices { get; } = [2, 4];
    public DocumentFormat SourceFormat { get; set; }
    public DocumentFormat TargetFormat { get; set; }
    public string SourceText { get => _sourceText; set => Set(ref _sourceText, value); }
    public string ResultText { get => _resultText; set => Set(ref _resultText, value); }
    public bool WriteResult { get; private set; }

    public int IndentSize
    {
        get => _indentSize;
        set
        {
            if (value is not (2 or 4) || !Set(ref _indentSize, value))
                return;
            _store.Current.IndentSize = value;
            if (!_store.Save())
                Status = "Settings could not be saved.";
        }
    }

    public ICommand FormatCommand { get; }
    public ICommand MinifyCommand { get; }
    public ICommand ValidateCommand { get; }
    public ICommand ConvertCommand { get; }

    private void Validate()
    {
        WriteResult = false;
        var result = FormatterService.Validate(SourceText, SourceFormat);
        Status = StatusText.From(result, "Valid.");
    }

    private void Run(CoreResult<string> result, string success, bool writeResult)
    {
        if (!result.Ok)
        {
            WriteResult = false;
            Status = StatusText.From(result, success);
            return;
        }
        ResultText = result.Value!;
        WriteResult = writeResult;
        Status = success;
    }

    private void OnError(Exception ex)
    {
        WriteResult = false;
        Status = ex.Message;
    }
}

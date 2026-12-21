using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Hash;

public sealed class DigestRow
{
    public string Name { get; init; } = "";
    public string Value { get; set; } = "";
}

public sealed class HashViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private string _inputText = "";
    private string _filePath = "";
    private bool _isFileMode;
    private string _encodeInput = "";
    private string _encodeOutput = "";
    private string _guid = "";

    public HashViewModel(SettingsDocument settings, ISettingsStore store)
    {
        _store = store;
        History = new ObservableCollection<HistoryEntry>(settings.History);
        Digests = new ObservableCollection<DigestRow>(
            new[] { "MD5", "SHA-1", "SHA-256", "SHA-384", "SHA-512" }
                .Select(name => new DigestRow { Name = name }));
        HashCommand = new RelayCommand(Hash, OnError);
        EncodeCommand = new RelayCommand(() => Encode(encode: true), OnError);
        DecodeCommand = new RelayCommand(() => Encode(encode: false), OnError);
        GuidCommand = new RelayCommand(NewGuid, OnError);
        CopyCommand = new RelayCommand(CopySelected, OnError);
    }

    public ObservableCollection<DigestRow> Digests { get; }
    public ObservableCollection<HistoryEntry> History { get; }
    public string[] EncodeOperations { get; } = ["Base64", "URL", "Hex"];
    public string SelectedEncodeOperation { get; set; } = "Base64";
    public string? SelectedCopyText { get; set; }

    public string InputText { get => _inputText; set => Set(ref _inputText, value); }
    public string FilePath { get => _filePath; set => Set(ref _filePath, value); }
    public bool IsFileMode { get => _isFileMode; set => Set(ref _isFileMode, value); }
    public string EncodeInput { get => _encodeInput; set => Set(ref _encodeInput, value); }
    public string EncodeOutput { get => _encodeOutput; set => Set(ref _encodeOutput, value); }
    public string Guid { get => _guid; set => Set(ref _guid, value); }

    public ICommand HashCommand { get; }
    public ICommand EncodeCommand { get; }
    public ICommand DecodeCommand { get; }
    public ICommand GuidCommand { get; }
    public ICommand CopyCommand { get; }

    private void Hash()
    {
        var result = IsFileMode ? HashService.HashFile(FilePath) : HashService.HashText(InputText);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }
        foreach (var row in Digests)
            row.Value = result.Value![row.Name];
        DigestsReset();
        if (IsFileMode)
            _store.Current.AddFileHistory("hash-file", FilePath, result.Value!);
        else
            _store.Current.AddTextHistory("hash-text", InputText, result.Value!);
        RefreshHistory();
        Status = SaveOr("Hashed with 5 algorithms.");
    }

    private void Encode(bool encode)
    {
        CoreResult<string> result = (SelectedEncodeOperation, encode) switch
        {
            ("Base64", true) => EncodingService.Base64Encode(EncodeInput),
            ("Base64", false) => EncodingService.Base64Decode(EncodeInput),
            ("URL", true) => EncodingService.UrlEncode(EncodeInput),
            ("URL", false) => EncodingService.UrlDecode(EncodeInput),
            ("Hex", true) => EncodingService.HexEncode(EncodeInput),
            _ => EncodingService.HexDecode(EncodeInput)
        };
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }
        EncodeOutput = result.Value!;
        var operation = SelectedEncodeOperation switch
        {
            "Base64" => encode ? "base64-encode" : "base64-decode",
            "URL" => encode ? "url-encode" : "url-decode",
            _ => encode ? "hex-encode" : "hex-decode"
        };
        _store.Current.AddTextHistory(operation, EncodeInput, new Dictionary<string, string> { ["result"] = result.Value! });
        RefreshHistory();
        Status = SaveOr("Done.");
    }

    private void NewGuid()
    {
        Guid = GuidService.NewGuid();
        Status = "GUID generated.";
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

    private void RefreshHistory()
    {
        History.Clear();
        foreach (var entry in _store.Current.History)
            History.Add(entry);
    }

    private string SaveOr(string success)
    {
        return _store.Save() ? success : "Settings could not be saved.";
    }

    private void DigestsReset()
    {
        PropertyChangedDigests();
    }

    private void PropertyChangedDigests()
    {
        var current = Digests.ToList();
        Digests.Clear();
        foreach (var row in current)
            Digests.Add(row);
    }

    private void OnError(Exception ex) => Status = ex.Message;
}

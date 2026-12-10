using System.Globalization;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Dns;

public sealed record DnsRow(string Type, string Name, string Ttl, string Data);

public sealed class DnsViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private readonly DnsLookupService _service;
    private string _name;
    private IReadOnlyList<DnsRow> _rows = [];

    public DnsViewModel(SettingsDocument settings, ISettingsStore store, DnsLookupService service)
    {
        _store = store;
        _service = service;
        _name = settings.LastDnsName;
        LookupCommand = new RelayCommand(Lookup, OnError);
    }

    public string Name { get => _name; set => Set(ref _name, value); }
    public IReadOnlyList<DnsRow> Rows { get => _rows; private set => Set(ref _rows, value); }
    public ICommand LookupCommand { get; }

    private void Lookup()
    {
        var result = _service.Lookup(Name);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        var trimmed = Name.Trim();
        Name = trimmed;
        Rows = result.Value!.Records.Select(record => new DnsRow(
            Display(record.Type),
            record.Name,
            record.Ttl.ToString(CultureInfo.InvariantCulture),
            record.Data)).ToList();
        _store.Current.LastDnsName = trimmed;
        Status = Rows.Count switch
        {
            0 => "No records.",
            1 => "1 record.",
            _ => $"{Rows.Count} records."
        };
        if (!_store.Save())
            Status = "Settings could not be saved.";
    }

    private static string Display(DnsRecordType type) => type switch
    {
        DnsRecordType.A => "A",
        DnsRecordType.Aaaa => "AAAA",
        DnsRecordType.Cname => "CNAME",
        DnsRecordType.Mx => "MX",
        DnsRecordType.Ns => "NS",
        DnsRecordType.Txt => "TXT",
        _ => type.ToString()
    };

    private void OnError(Exception ex) => Status = ex.Message;
}

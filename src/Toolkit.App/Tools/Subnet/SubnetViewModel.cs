using System.Collections.ObjectModel;
using System.Windows.Input;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.Subnet;

public sealed class SubnetViewModel : ViewModelBase
{
    private readonly ISettingsStore _store;
    private string _cidr;
    private string _mask = "";
    private string _targetPrefix = "";
    private SubnetInfo? _current;
    private string _prefixLength = "";
    private string _subnetMask = "";
    private string _wildcardMask = "";
    private string _networkAddress = "";
    private string _broadcastAddress = "";
    private string _firstHost = "";
    private string _lastHost = "";
    private string _usableHostCount = "";
    private string _addressBinary = "";
    private string _maskBinary = "";

    public SubnetViewModel(SettingsDocument settings, ISettingsStore store)
    {
        _store = store;
        _cidr = settings.LastCidr;
        Splits = new ObservableCollection<SubnetSummary>();
        CalculateCommand = new RelayCommand(Calculate, OnError);
        SplitCommand = new RelayCommand(Split, OnError);
    }

    public string Cidr { get => _cidr; set => Set(ref _cidr, value); }
    public string Mask { get => _mask; set => Set(ref _mask, value); }
    public string TargetPrefix { get => _targetPrefix; set => Set(ref _targetPrefix, value); }
    public string PrefixLength { get => _prefixLength; private set => Set(ref _prefixLength, value); }
    public string SubnetMask { get => _subnetMask; private set => Set(ref _subnetMask, value); }
    public string WildcardMask { get => _wildcardMask; private set => Set(ref _wildcardMask, value); }
    public string NetworkAddress { get => _networkAddress; private set => Set(ref _networkAddress, value); }
    public string BroadcastAddress { get => _broadcastAddress; private set => Set(ref _broadcastAddress, value); }
    public string FirstHost { get => _firstHost; private set => Set(ref _firstHost, value); }
    public string LastHost { get => _lastHost; private set => Set(ref _lastHost, value); }
    public string UsableHostCount { get => _usableHostCount; private set => Set(ref _usableHostCount, value); }
    public string AddressBinary { get => _addressBinary; private set => Set(ref _addressBinary, value); }
    public string MaskBinary { get => _maskBinary; private set => Set(ref _maskBinary, value); }
    public ObservableCollection<SubnetSummary> Splits { get; }
    public ICommand CalculateCommand { get; }
    public ICommand SplitCommand { get; }

    private void Calculate()
    {
        CoreResult<SubnetInfo> result;
        if (string.IsNullOrWhiteSpace(Cidr))
            result = CoreResult<SubnetInfo>.Fail("Enter an IPv4 address and prefix or mask.");
        else if (Cidr.Contains('/'))
            result = SubnetService.CalculateCidr(Cidr);
        else
            result = SubnetService.CalculateMask(Cidr, Mask);

        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }

        Splits.Clear();
        Show(result.Value!);
        var saved = result.Value!.Address + "/" + result.Value.PrefixLength;
        Cidr = saved;
        _store.Current.LastCidr = saved;
        Status = _store.Save() ? "Calculated." : "Settings could not be saved.";
    }

    private void Split()
    {
        if (_current is null)
        {
            Status = "Enter an IPv4 address and prefix or mask.";
            return;
        }
        if (!int.TryParse(TargetPrefix, out var prefix))
        {
            Status = $"Choose a prefix more specific than /{_current.PrefixLength}.";
            return;
        }
        var result = SubnetService.Split(_current, prefix);
        if (!result.Ok)
        {
            Status = result.Error!;
            return;
        }
        Splits.Clear();
        foreach (var row in result.Value!)
            Splits.Add(row);
        Status = $"Split into {result.Value!.Count} networks.";
    }

    private void Show(SubnetInfo info)
    {
        _current = info;
        PrefixLength = info.PrefixLength.ToString();
        SubnetMask = info.SubnetMask;
        WildcardMask = info.WildcardMask;
        NetworkAddress = info.NetworkAddress;
        BroadcastAddress = info.BroadcastAddress;
        FirstHost = info.FirstHost;
        LastHost = info.LastHost;
        UsableHostCount = info.UsableHostCount.ToString();
        AddressBinary = info.AddressBinary;
        MaskBinary = info.MaskBinary;
    }

    private void OnError(Exception ex) => Status = ex.Message;
}

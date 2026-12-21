using System.Windows;
using System.Windows.Controls;
using Toolkit.App.Shell;
using Toolkit.App.Tools.Dns;
using Toolkit.App.Tools.Environment;
using Toolkit.App.Tools.Formatter;
using Toolkit.App.Tools.Hash;
using Toolkit.App.Tools.Regex;
using Toolkit.App.Tools.Subnet;
using Toolkit.App.Tools.Rename;
using Toolkit.App.Tools.Snippets;
using Toolkit.App.Tools.Notes;
using Toolkit.App.Tools.Disk;
using Toolkit.App.Tools.Http;
using Toolkit.App.Tools.Scan;
using Toolkit.App.Tools.Ping;
using Toolkit.App.Tools.Process;
using Toolkit.App.Tools.Timestamp;

namespace Toolkit.App;

public partial class MainWindow : Window
{
    private readonly SettingsStore _store;
    private readonly List<IToolModule> _modules;
    private bool _loading = true;

    public MainWindow(SettingsStore store)
    {
        _store = store;
        _modules =
        [
            new HashToolModule(),
            new FormatterToolModule(),
            new SubnetToolModule(),
            new TimestampToolModule(),
            new RegexToolModule(),
            new EnvironmentToolModule(),
            new DnsToolModule(),
            new FileRenamerToolModule(),
            new TextExpanderToolModule(),
            new QuickNotesToolModule(),
            new DiskAnalyzerToolModule(),
            new HttpClientToolModule(),
            new PortScannerToolModule(),
            new PingToolModule(),
            new ProcessToolModule()
        ];
        InitializeComponent();
        ToolList.ItemsSource = _modules;
        var selected = _modules.FirstOrDefault(module => module.Id == store.Current.LastToolId) ?? _modules[0];
        ToolList.SelectedItem = selected;
        _loading = false;
        ShowModule(selected);
    }

    private void ToolList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ToolList.SelectedItem is not IToolModule module)
            return;
        _store.Current.LastToolId = module.Id;
        var saved = _store.Save();
        ShowModule(module);
        if (!saved && ToolContent.Content is FrameworkElement { DataContext: ViewModelBase model })
            model.Status = "Settings could not be saved.";
    }

    private void ShowModule(IToolModule module)
    {
        try
        {
            var view = module.CreateView(_store.Current, _store);
            ToolContent.Content = view;
            if (_store.StartupStatus is not null && view.DataContext is ViewModelBase model && string.IsNullOrEmpty(model.Status))
                model.Status = _store.StartupStatus;
        }
        catch (Exception ex)
        {
            ToolContent.Content = new TextBlock { Text = ex.Message, Margin = new Thickness(12), TextWrapping = TextWrapping.Wrap };
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _store.Save();
        base.OnClosed(e);
    }
}

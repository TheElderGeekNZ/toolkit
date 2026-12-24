using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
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
using Toolkit.App.Tools.Clipboard;
using Toolkit.App.Tools.CodeSnippets;
using Toolkit.App.Tools.Duplicates;
using Toolkit.App.Tools.Startup;
using Toolkit.App.Tools.Resources;
using Toolkit.App.Tools.Connections;
using Toolkit.App.Tools.ColorPicker;
using Toolkit.App.Tools.WindowLayout;
using Toolkit.App.Tools.Registry;
using Toolkit.App.Tools.Screenshot;
using Toolkit.App.Tools.Timestamp;
using Toolkit.Core;

namespace Toolkit.App;

public partial class MainWindow : Window
{
    private readonly SettingsStore _store;
    private readonly ClipboardCatalog _clipboardCatalog;
    private readonly WindowsClipboardSource _clipboardSource;
    private readonly ClipboardWatcher _clipboardWatcher;
    private readonly List<IToolModule> _modules;
    private readonly PrintScreenHotkey _printScreen = new();
    private bool _hotkeyFailed;
    private bool _loading = true;

    public MainWindow(SettingsStore store)
    {
        _store = store;
        _clipboardCatalog = new ClipboardCatalog(store.Current.PinnedClipboardItems);
        _clipboardSource = new WindowsClipboardSource();
        _clipboardWatcher = new ClipboardWatcher(_clipboardCatalog, _clipboardSource, OnClipboardChanged);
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
            new ProcessToolModule(),
            new ClipboardToolModule(_clipboardCatalog, _clipboardSource),
            new CodeSnippetsToolModule(),
            new DuplicateFinderToolModule(),
            new StartupToolModule(),
            new ResourceToolModule(),
            new ConnectionToolModule(),
            new ColorPickerToolModule(),
            new WindowLayoutToolModule(),
            new RegistryToolModule(),
            new ScreenshotToolModule()
        ];
        InitializeComponent();
        ToolList.ItemsSource = _modules;
        var selected = _modules.FirstOrDefault(module => module.Id == store.Current.LastToolId) ?? _modules[0];
        ToolList.SelectedItem = selected;
        _loading = false;
        ShowModule(selected);
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        _clipboardWatcher.Start(hwnd);
        _hotkeyFailed = !_printScreen.Register(hwnd);
        _printScreen.Pressed += OnPrintScreen;
        if (_hotkeyFailed &&
            ToolList.SelectedItem is IToolModule { Id: "screenshot" } &&
            ToolContent.Content is FrameworkElement { DataContext: ViewModelBase model })
            model.Status = "The Print Screen hotkey is unavailable.";
    }

    private void OnClipboardChanged(bool readOk)
    {
        if (ToolContent.Content is FrameworkElement { DataContext: ClipboardViewModel model })
            model.RefreshFromCatalog(readOk);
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
        if (_hotkeyFailed &&
            module.Id == "screenshot" &&
            ToolContent.Content is FrameworkElement { DataContext: ViewModelBase screenshotModel })
            screenshotModel.Status = "The Print Screen hotkey is unavailable.";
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

    private void OnPrintScreen()
    {
        if (WindowsScreenCapture.IsCapturing)
            return;
        var capture = new WindowsScreenCapture().CaptureRegion();
        if (!capture.Ok)
        {
            if (capture.Error != "The capture was canceled." &&
                ToolContent.Content is FrameworkElement { DataContext: ViewModelBase model })
                model.Status = capture.Error!;
            return;
        }

        var module = _modules.First(item => item.Id == "screenshot");
        if (!Equals(ToolList.SelectedItem, module))
            ToolList.SelectedItem = module;
        if (ToolContent.Content is ScreenshotView view)
            view.AcceptCapture(capture.Value!);
    }

    protected override void OnClosed(EventArgs e)
    {
        _clipboardWatcher.Stop();
        _printScreen.Dispose();
        _store.Save();
        base.OnClosed(e);
    }
}

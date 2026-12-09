using System.Windows;
using System.Windows.Controls;
using System.Xml;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;
using Toolkit.Core;

namespace Toolkit.App.Tools.Formatter;

public partial class FormatterView : UserControl
{
    private readonly FormatterViewModel _model;

    public FormatterView(FormatterViewModel model)
    {
        InitializeComponent();
        _model = model;
        DataContext = model;
        ApplyHighlighting();
    }

    private void Action_Click(object sender, RoutedEventArgs e)
    {
        _model.SourceText = SourceEditor.Text;
        // ButtonBase raises Click, then executes Command. Copy the result after that command.
        Dispatcher.BeginInvoke(() =>
        {
            if (_model.WriteResult)
                ResultEditor.Text = _model.ResultText;
        });
    }

    private void Format_Changed(object sender, SelectionChangedEventArgs e) => ApplyHighlighting();

    private void ApplyHighlighting()
    {
        if (SourceEditor is null || _model is null)
            return;
        SourceEditor.SyntaxHighlighting = _model.SourceFormat switch
        {
            DocumentFormat.Xml => HighlightingManager.Instance.GetDefinition("XML"),
            DocumentFormat.Json => LoadJsonHighlighting(),
            _ => LoadJsonHighlighting()
        };
    }

    private static IHighlightingDefinition LoadJsonHighlighting()
    {
        var uri = new Uri("pack://application:,,,/Tools/Formatter/JsonHighlighting.xshd");
        var stream = Application.GetResourceStream(uri)!.Stream;
        using var reader = XmlReader.Create(stream);
        return HighlightingLoader.Load(reader, HighlightingManager.Instance);
    }
}

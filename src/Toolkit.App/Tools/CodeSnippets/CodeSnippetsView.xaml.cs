using System.Windows;
using System.Windows.Controls;

namespace Toolkit.App.Tools.CodeSnippets;

public partial class CodeSnippetsView : UserControl
{
    private readonly CodeSnippetsViewModel _model;

    public CodeSnippetsView(CodeSnippetsViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var question = _model.PrepareDelete();
        if (question is null)
            return;

        var answer = MessageBox.Show(
            Window.GetWindow(this),
            question,
            "Code Snippets",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes)
            return;
        _model.Delete();
    }
}

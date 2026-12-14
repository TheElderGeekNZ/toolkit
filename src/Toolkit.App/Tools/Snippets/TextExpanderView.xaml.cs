using System.Windows;
using System.Windows.Controls;

namespace Toolkit.App.Tools.Snippets;

public partial class TextExpanderView : UserControl
{
    private readonly TextExpanderViewModel _model;

    public TextExpanderView(TextExpanderViewModel model)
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
            "Text Expander",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes)
            return;
        _model.Delete();
    }
}
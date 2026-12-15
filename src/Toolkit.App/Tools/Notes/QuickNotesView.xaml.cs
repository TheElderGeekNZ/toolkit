using System.Windows;
using System.Windows.Controls;

namespace Toolkit.App.Tools.Notes;

public partial class QuickNotesView : UserControl
{
    private readonly QuickNotesViewModel _model;

    public QuickNotesView(QuickNotesViewModel model)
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
            "Quick Notes",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes)
            return;
        _model.Delete();
    }
}
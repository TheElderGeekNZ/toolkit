using System.Windows.Controls;

namespace Toolkit.App.Tools.ColorPicker;

public partial class ColorPickerView : UserControl
{
    private readonly ColorPickerViewModel _model;

    public ColorPickerView(ColorPickerViewModel model)
    {
        _model = model;
        InitializeComponent();
        DataContext = model;
    }

    private void History_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox { SelectedItem: string hex })
            _model.SelectHistory(hex);
    }
}

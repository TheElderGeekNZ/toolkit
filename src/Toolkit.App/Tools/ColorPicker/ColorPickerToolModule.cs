using System.Windows;
using Toolkit.App.Shell;
using Toolkit.Core;

namespace Toolkit.App.Tools.ColorPicker;

public sealed class ColorPickerToolModule : IToolModule
{
    public string Id => "color-picker";
    public string Title => "Color Picker and Palette";

    public FrameworkElement CreateView(SettingsDocument settings, ISettingsStore store) =>
        new ColorPickerView(new ColorPickerViewModel(settings, store, new WindowsScreenColorSource()));
}

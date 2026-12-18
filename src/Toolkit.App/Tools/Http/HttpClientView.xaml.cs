using System.Windows.Controls;

namespace Toolkit.App.Tools.Http;

public partial class HttpClientView : UserControl
{
    public HttpClientView(HttpClientViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace zennplay_launcher.Views.Controls
{
    public partial class AppListControl : UserControl
    {
        public AppListControl()
        {
            InitializeComponent();
            NoAppInfo.BannerText.Text = "No apps or games found";
        }
    }
}
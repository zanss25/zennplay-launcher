using Avalonia.Controls;
using zennplay_launcher.Themes;

namespace zennplay_launcher.Views
{
    public partial class SettingsWindow : Window
    {
        public SettingsWindow()
        {
            InitializeComponent();

            WindowExtensions.ApplyPlatformDecorations(this);

            TitleBar.ShowCloseButton = true;
            TitleBar.ShowMaximizeButton = false;
            TitleBar.ShowMinimizeButton = false;
        }
    }
}

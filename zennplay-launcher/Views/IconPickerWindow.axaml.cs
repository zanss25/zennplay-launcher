using Avalonia.Controls;
using zennplay_launcher.Themes;

namespace zennplay_launcher.Views
{
    public partial class IconPickerWindow : Window
    {
        public IconPickerWindow()
        {
            InitializeComponent();

            WindowExtensions.ApplyPlatformDecorations(this);

            TitleBar.ShowCloseButton = true;
            TitleBar.ShowMaximizeButton = false;
            TitleBar.ShowMinimizeButton = false;
        }
    }
}

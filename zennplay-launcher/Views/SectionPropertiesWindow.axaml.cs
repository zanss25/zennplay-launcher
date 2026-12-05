using Avalonia.Controls;
using zennplay_launcher.Themes;

namespace zennplay_launcher.Views
{
    public partial class SectionPropertiesWindow : Window
    {
        public SectionPropertiesWindow()
        {
            InitializeComponent();

            WindowExtensions.ApplyPlatformDecorations(this);

            TitleBar.ShowCloseButton = true;
            TitleBar.ShowMaximizeButton = false;
            TitleBar.ShowMinimizeButton = false;
        }
    }
}

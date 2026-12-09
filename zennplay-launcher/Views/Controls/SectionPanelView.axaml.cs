using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using zennplay_launcher.Models;
using zennplay_launcher.ViewModels;

namespace zennplay_launcher.Views.Controls
{
    public partial class SectionPanelView : UserControl
    {
        public SectionPanelView()
        {
            InitializeComponent();
        }

        private void AppItem_PointerPressed(object? sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(sender as Visual).Properties.IsRightButtonPressed) return;

            if (sender is Control { DataContext: AppModel app } && DataContext is SectionViewModel vm)
                vm.SelectForContext(app);
        }

    }
}
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using System.Diagnostics;
using zennplay_launcher.Models;
using zennplay_launcher.ViewModels;

namespace zennplay_launcher.Views.Controls
{
    public partial class AppPanelView : UserControl
    {
        public static readonly StyledProperty<bool> ShowBackButtonProperty =
            AvaloniaProperty.Register<AppPanelView, bool>(nameof(ShowBackButton), defaultValue: false);

        public bool ShowBackButton
        {
            get => GetValue(ShowBackButtonProperty);
            set => SetValue(ShowBackButtonProperty, value);
        }

        public AppPanelView()
        {
            InitializeComponent();
        }

        private void ActionItem_Click(object? sender, RoutedEventArgs e)
        {
            var action = (sender as Button)?.DataContext as AppActionModel;
            var vm = DataContext as SectionViewModel;

            Debug.WriteLine($"action: {action?.DisplayName ?? "NULL"}, " +
                            $"DataContext view: {DataContext?.GetType().Name ?? "NULL"}");

            if (action != null && vm != null)
            {
                vm.LaunchActionCommand.Execute(action);
            }

            ActionsSplitBtn.Flyout?.Hide();
        }
    }
}

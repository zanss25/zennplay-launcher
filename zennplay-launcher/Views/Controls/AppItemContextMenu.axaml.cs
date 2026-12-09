using System;
using System.ComponentModel;
using System.Linq;
using Avalonia.Controls;
using Avalonia.VisualTree;
using zennplay_launcher.Models;
using zennplay_launcher.ViewModels;

namespace zennplay_launcher.Views.Controls
{
    public partial class AppItemContextMenu : ContextMenu
    {
        protected override Type StyleKeyOverride => typeof(ContextMenu);

        public AppItemContextMenu()
        {
            InitializeComponent();
            Opening += OnContextMenuOpening;
        }

        private void OnContextMenuOpening(object? sender, CancelEventArgs e)
        {
            if (PlacementTarget?.DataContext is not AppModel clickedApp)
                return;

            var ownerControl = PlacementTarget.FindAncestorOfType<UserControl>();
            if (ownerControl?.DataContext is not SectionViewModel vm)
                return;

            // Jika item yang diklik kanan belum termasuk di SelectedApps,
            // ganti seleksi dengan item tersebut; jika sudah termasuk, pertahankan multi-selection.
            vm.SelectForContext(clickedApp);
        }
    }
}

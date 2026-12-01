using System;
using Avalonia.Controls;

namespace zennplay_launcher.Views.Controls
{
    public partial class AppItemContextMenu : ContextMenu
    {
        protected override Type StyleKeyOverride => typeof(ContextMenu);

        public AppItemContextMenu()
        {
            InitializeComponent();
        }
    }
}

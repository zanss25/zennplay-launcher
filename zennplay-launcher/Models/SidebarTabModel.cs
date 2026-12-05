using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace zennplay_launcher.Models
{
    public partial class SidebarTabModel
    {
        public required string Id { get; set; }
        public required string Name { get; set; }
        public string? Icon { get; set; }

    }

    public partial class SidebarTabsList
    {
        public static List<SidebarTabModel> DefaultTabs =>
        [
            new SidebarTabModel { Id = "library", Name = "Library", Icon = "folder" },
            new SidebarTabModel { Id = "favorites", Name = "Favorites", Icon = "star" },
            new SidebarTabModel { Id = "boards", Name = "Boards", Icon = "columns" },
            new SidebarTabModel { Id = "relics", Name = "Relics", Icon = "trophy" }
        ];
    }

}

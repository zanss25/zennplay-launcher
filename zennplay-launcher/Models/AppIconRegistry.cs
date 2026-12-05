using System;
using System.Collections.Generic;
using System.Linq;

namespace zennplay_launcher.Models
{
    public enum FaFontStyle
    {
        Solid,
        Regular,
        Brands
    }

    public sealed record AppIconDefinition(string Key, string DisplayName, string Glyph, FaFontStyle Style = FaFontStyle.Solid);

    /// <summary>
    /// Pusat daftar ikon Font Awesome 7 yang dapat dipakai di seluruh aplikasi.
    /// Untuk menambah atau mengganti ikon, cukup ubah atau tambahkan entri di daftar <see cref="All"/>.
    /// </summary>
    public static class AppIconRegistry
    {
        public static readonly AppIconDefinition DefaultIcon = new("folder", "Folder", "\uf07b");

        public static IReadOnlyList<AppIconDefinition> All { get; } =
        [
            // Gaming & Library
            new("gamepad", "Gamepad", "\uf11b"),
            new("trophy", "Trophy", "\uf091"),
            new("crown", "Crown", "\uf521"),
            new("dragon", "Dragon", "\uf6d5"),
            new("ghost", "Ghost", "\uf6e2"),
            new("dice", "Dice", "\uf522"),
            new("puzzle", "Puzzle", "\uf12e"),
            new("rocket", "Rocket", "\uf135"),
            new("shield", "Shield", "\uf132"),
            new("bolt", "Bolt", "\uf0e7"),
            new("fire", "Fire", "\uf06d"),

            // Organization & Sections
            new("folder", "Folder", "\uf07b"),
            new("layer-group", "Layers", "\uf5fd"),
            new("book-open", "Library", "\uf518"),
            new("box", "Box", "\uf466"),
            new("bookmark", "Bookmark", "\uf02e"),
            new("star", "Star", "\uf005"),
            new("heart", "Heart", "\uf004"),
            new("tag", "Tag", "\uf02b"),
            new("columns", "Boards", "\uf0db"),
            new("list", "List", "\uf03a"),
            new("compass", "Compass", "\uf14e"),

            // Apps, Tools & Media
            new("desktop", "Desktop", "\uf390"),
            new("terminal", "Terminal", "\uf120"),
            new("code", "Code", "\uf121"),
            new("wrench", "Tools", "\uf0ad"),
            new("gear", "Settings", "\uf013"),
            new("cube", "Cube", "\uf1b2"),
            new("music", "Music", "\uf001"),
            new("film", "Video", "\uf008"),
            new("image", "Image", "\uf03e"),
            new("globe", "Web", "\uf0ac"),
            new("download", "Downloads", "\uf019"),
        ];

        private static readonly Dictionary<string, AppIconDefinition> ByKey =
            All.ToDictionary(i => i.Key, StringComparer.OrdinalIgnoreCase);

        public static AppIconDefinition Resolve(string? iconKey)
        {
            if (string.IsNullOrWhiteSpace(iconKey))
                return DefaultIcon;

            if (ByKey.TryGetValue(iconKey.Trim(), out var def))
                return def;

            // Fallback: jika user langsung menyimpan raw unicode glyph
            return new AppIconDefinition(iconKey, iconKey, iconKey, FaFontStyle.Solid);
        }
    }
}

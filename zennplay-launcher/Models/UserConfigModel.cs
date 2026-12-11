using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace zennplay_launcher.Models
{
    // ============================================================
    // MAIN CONFIG MODEL
    // ============================================================
    public partial class UserConfigModel
    {
        public GeneralSettings General { get; set; } = new GeneralSettings();
        public AppearanceSettings Appearance { get; set; } = new AppearanceSettings();
        public DirectoriesSettings Directories { get; set; } = new DirectoriesSettings();
        public BackupSettings Backup { get; set; } = new BackupSettings();
        public TraySettings Tray { get; set; } = new TraySettings();
        public AdvancedSettings Advanced { get; set; } = new AdvancedSettings();
    }

    // ============================================================
    // ENUMS
    // ============================================================
    public enum Modifiers
    {
        Shift,
        Ctrl,
        Alt
    }
    public enum PostLaunchActions
    {
        MinimizeLauncher,
        CloseLauncher,
        DoNothing
    }
    public enum SectionViewModes
    {
        GridView,
        ListView,
        PanelView
    }

    // ============================================================
    // SETTINGS SECTIONS
    // ============================================================
    public partial class GeneralSettings
    {
        public int DefaultStartingSectionId { get; set; } = 0;
        public bool CloseToTray { get; set; } = true;
        public bool StartAtLogin { get; set; } = true;
        public PostLaunchActions GamePostLaunchAction { get; set; } = PostLaunchActions.MinimizeLauncher;
        public PostLaunchActions AppPostLaunchAction { get; set; } = PostLaunchActions.MinimizeLauncher;
        public Modifiers BypassLaunchActionModifier { get; set; } = Modifiers.Shift;
        public string DefaultSortOption { get; set; } = "title";
        public SectionViewModes DefaultViewMode { get; set; } = SectionViewModes.GridView;
    }
    public partial class AppearanceSettings : ObservableObject
    {
        [ObservableProperty] private string _activeTheme = "ObsidianPurple";
        [ObservableProperty] private string _activeFontCommon = "Segoe UI";
        [ObservableProperty] private string _activeFontPrimary = "Segoe UI";
        [ObservableProperty] private bool _enableWindowEffects = true;
        [ObservableProperty] private int _blurIntensity = 20;
        [ObservableProperty] private double _dimOpacity = 30;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(EffectiveCoverCornerRadius))]
        [NotifyPropertyChangedFor(nameof(EffectiveIconCornerRadius))]
        private bool _imageRoundedCorners = false;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(EffectiveCoverCornerRadius))]
        private int _coverCornerRadius = 8;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(EffectiveIconCornerRadius))]
        private int _iconCornerRadius = 4;

        // Properti turunan: tidak disimpan ke JSON, tapi memberi notifikasi otomatis
        [JsonIgnore]
        public CornerRadius EffectiveCoverCornerRadius => new(ImageRoundedCorners ? CoverCornerRadius : 0);

        [JsonIgnore]
        public CornerRadius EffectiveIconCornerRadius => new(ImageRoundedCorners ? IconCornerRadius : 0);
    }
    public partial class DirectoriesSettings
    {
        public string DefaultAppsDir { get; set; } = string.Empty;
        public string DefaultCoversSourceDir { get; set; } = string.Empty;
        public string DefaultIconsSourceDir { get; set; } = string.Empty;
        public string DefaultBackgroundsSourceDir { get; set; } = string.Empty;
    }
    public partial class BackupSettings
    {
        public bool EnableAutoBackup { get; set; } = true;
        public double AutoBackupFrequency { get; set; } = 30; // dalam hari
        public string BackupCustomDestination { get; set; } = string.Empty;
    }
    public partial class TraySettings : ObservableObject
    {
        public const int MinItems = 1;
        public const int MaxItems = 15;

        [ObservableProperty] private bool _showRecentApps = true;
        [ObservableProperty] private int _maxRecentApps = 5;
        [ObservableProperty] private List<Guid> _recentAppsExcludedSectionIds = new();
        [ObservableProperty] private bool _showSections = true;
        [ObservableProperty] private int _maxSections = 5;
        [ObservableProperty] private bool _showLibrary = true;
        [ObservableProperty] private bool _showFavorites = true;
        [ObservableProperty] private bool _showBoards = true;
        [ObservableProperty] private bool _showRelics = true;
        [ObservableProperty] private bool _showOpenZennPlay = false;
        [ObservableProperty] private bool _showSettings = true;

        partial void OnMaxRecentAppsChanged(int value)
        {
            int clamped = Math.Clamp(value, MinItems, MaxItems);
            if (clamped != value)
                MaxRecentApps = clamped;
        }

        partial void OnMaxSectionsChanged(int value)
        {
            int clamped = Math.Clamp(value, MinItems, MaxItems);
            if (clamped != value)
                MaxSections = clamped;
        }
    }
    public partial class AdvancedSettings
    {
        public bool EnableLogging { get; set; } = false;
    }
}
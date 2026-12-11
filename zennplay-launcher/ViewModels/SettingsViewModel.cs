using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using zennplay_launcher.Models;
using zennplay_launcher.Services;
using zennplay_launcher.Services.Repositories;
using zennplay_launcher.Themes;

namespace zennplay_launcher.ViewModels
{
    public sealed record SettingsOptionItem<T>(T Value, string DisplayName);

    public partial class TrayExcludedSectionOption : ObservableObject
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public string? Icon { get; init; }
        [ObservableProperty] private bool _isExcluded;
    }

    public partial class SettingsViewModel : ViewModelBase
    {
        private readonly SectionRepository _sectionRepo = new();
        private bool _isInitializing = true;

        public IStorageProvider? StorageProvider { get; set; }

        public string BrandLabel => AppInfo.BrandText;
        public string AppVersionLabel => $"Version {AppInfo.Version}";

        // Sidebar Categories
        public ObservableCollection<BasicTabModel> SettingsTabs { get; } =
        [
            new BasicTabModel { Id = "general", Name = "General", Icon = "gear" },
            new BasicTabModel { Id = "appearance", Name = "Appearance", Icon = "image" },
            new BasicTabModel { Id = "directories", Name = "Directories", Icon = "folder" },
            new BasicTabModel { Id = "backup", Name = "Backup", Icon = "download" },
            new BasicTabModel { Id = "tray", Name = "Tray", Icon = "desktop" },
            new BasicTabModel { Id = "advanced", Name = "Advanced", Icon = "code" }
        ];

        [ObservableProperty] private BasicTabModel? _selectedTab;

        public bool IsGeneralTab => SelectedTab?.Id == "general";
        public bool IsAppearanceTab => SelectedTab?.Id == "appearance";
        public bool IsDirectoriesTab => SelectedTab?.Id == "directories";
        public bool IsBackupTab => SelectedTab?.Id == "backup";
        public bool IsTrayTab => SelectedTab?.Id == "tray";
        public bool IsAdvancedTab => SelectedTab?.Id == "advanced";

        // ============================================================
        // OPTION LISTS
        // ============================================================
        public ObservableCollection<SettingsOptionItem<int>> StartingSectionOptions { get; } =
        [
            new SettingsOptionItem<int>(0, "First Available Section")
        ];

        public ObservableCollection<SettingsOptionItem<string>> SortOptions { get; } =
        [
            new SettingsOptionItem<string>("title", "Title"),
            new SettingsOptionItem<string>("release_date", "Release Date"),
            new SettingsOptionItem<string>("user_rating", "User Rating"),
            new SettingsOptionItem<string>("created_at", "Date Added"),
            new SettingsOptionItem<string>("last_launched", "Last Launched")
        ];

        public ObservableCollection<SettingsOptionItem<SectionViewModes>> ViewModeOptions { get; } =
        [
            new SettingsOptionItem<SectionViewModes>(SectionViewModes.GridView, "Grid View"),
            new SettingsOptionItem<SectionViewModes>(SectionViewModes.ListView, "List View"),
            new SettingsOptionItem<SectionViewModes>(SectionViewModes.PanelView, "Panel View")
        ];

        public ObservableCollection<SettingsOptionItem<PostLaunchActions>> PostLaunchActionOptions { get; } =
        [
            new SettingsOptionItem<PostLaunchActions>(PostLaunchActions.MinimizeLauncher, "Minimize Launcher"),
            new SettingsOptionItem<PostLaunchActions>(PostLaunchActions.CloseLauncher, "Close Launcher"),
            new SettingsOptionItem<PostLaunchActions>(PostLaunchActions.DoNothing, "Do Nothing")
        ];

        public ObservableCollection<SettingsOptionItem<Modifiers>> ModifierOptions { get; } =
        [
            new SettingsOptionItem<Modifiers>(Modifiers.Shift, "Shift"),
            new SettingsOptionItem<Modifiers>(Modifiers.Ctrl, "Ctrl"),
            new SettingsOptionItem<Modifiers>(Modifiers.Alt, "Alt")
        ];

        public ObservableCollection<string> AvailableThemes { get; } = ["ObsidianPurple"];
        public ObservableCollection<string> AvailableFonts { get; } = ["Segoe UI", "Inter"];

        // ============================================================
        // GENERAL SETTINGS
        // ============================================================
        [ObservableProperty] private SettingsOptionItem<int>? _selectedStartingSection;
        [ObservableProperty] private SettingsOptionItem<string>? _selectedDefaultSort;
        [ObservableProperty] private SettingsOptionItem<SectionViewModes>? _selectedDefaultViewMode;
        [ObservableProperty] private SettingsOptionItem<PostLaunchActions>? _selectedGamePostLaunchAction;
        [ObservableProperty] private SettingsOptionItem<PostLaunchActions>? _selectedAppPostLaunchAction;
        [ObservableProperty] private SettingsOptionItem<Modifiers>? _selectedBypassModifier;
        [ObservableProperty] private bool _closeToTray;
        [ObservableProperty] private bool _startAtLogin;

        // ============================================================
        // APPEARANCE SETTINGS
        // ============================================================
        [ObservableProperty] private string _activeTheme = "ObsidianPurple";
        [ObservableProperty] private string _activeFontCommon = "Segoe UI";
        [ObservableProperty] private string _activeFontPrimary = "Segoe UI";
        [ObservableProperty] private bool _enableWindowEffects;
        [ObservableProperty] private int _blurIntensity;
        [ObservableProperty] private double _dimOpacity;
        [ObservableProperty] private bool _imageRoundedCorners;
        [ObservableProperty] private int _coverCornerRadius;
        [ObservableProperty] private int _iconCornerRadius;

        // ============================================================
        // DIRECTORIES SETTINGS
        // ============================================================
        [ObservableProperty] private string _defaultAppsDir = string.Empty;
        [ObservableProperty] private string _defaultCoversSourceDir = string.Empty;
        [ObservableProperty] private string _defaultIconsSourceDir = string.Empty;
        [ObservableProperty] private string _defaultBackgroundsSourceDir = string.Empty;

        // ============================================================
        // BACKUP SETTINGS
        // ============================================================
        [ObservableProperty] private bool _enableAutoBackup;
        [ObservableProperty] private double _autoBackupFrequency;
        [ObservableProperty] private string _backupCustomDestination = string.Empty;

        // ============================================================
        // TRAY SETTINGS
        // ============================================================
        [ObservableProperty] private bool _showRecentApps;
        [ObservableProperty] private int _maxRecentApps = 5;
        [ObservableProperty] private bool _showSections;
        [ObservableProperty] private int _maxSections = 5;
        [ObservableProperty] private bool _showLibrary;
        [ObservableProperty] private bool _showFavorites;
        [ObservableProperty] private bool _showBoards;
        [ObservableProperty] private bool _showRelics;
        [ObservableProperty] private bool _showOpenZennPlay;
        [ObservableProperty] private bool _showSettings;
        public ObservableCollection<TrayExcludedSectionOption> TrayExcludedSections { get; } = [];

        // ============================================================
        // ADVANCED SETTINGS
        // ============================================================
        [ObservableProperty] private bool _enableLogging;

        public SettingsViewModel()
        {
            SelectedTab = SettingsTabs.First();
            LoadFromActiveConfig();
            _ = LoadStartingSectionsAsync();
        }

        private async Task LoadStartingSectionsAsync()
        {
            if (AppLibraryService.Instance.Sections.Count == 0)
            {
                await AppLibraryService.Instance.ReloadSectionsAsync(notify: false);
            }

            var sections = AppLibraryService.Instance.Sections.ToList();
            StartingSectionOptions.Clear();
            StartingSectionOptions.Add(new SettingsOptionItem<int>(0, "First Available Section"));

            for (int i = 0; i < sections.Count; i++)
            {
                StartingSectionOptions.Add(new SettingsOptionItem<int>(i + 1, sections[i].Name));
            }

            _isInitializing = true;
            SelectedStartingSection = StartingSectionOptions.FirstOrDefault(x => x.Value == App.ActiveConfig.General.DefaultStartingSectionId)
                                      ?? StartingSectionOptions.First();

            // Populate Tray Excluded Sections & bersihkan ID section yang sudah terhapus
            foreach (var old in TrayExcludedSections)
            {
                old.PropertyChanged -= OnTrayExcludedSectionOptionChanged;
            }
            TrayExcludedSections.Clear();

            var validIds = sections.Select(s => s.Id).ToHashSet();
            var configuredExcluded = App.ActiveConfig.Tray.RecentAppsExcludedSectionIds ?? [];
            if (sections.Count > 0 && configuredExcluded.Count > 0)
            {
                var cleaned = configuredExcluded.Where(validIds.Contains).Distinct().ToList();
                if (cleaned.Count != configuredExcluded.Count)
                {
                    App.ActiveConfig.Tray.RecentAppsExcludedSectionIds = cleaned;
                    ConfigServices.SaveConfig(App.ActiveConfig);
                    configuredExcluded = cleaned;
                }
            }
            var excludedSet = configuredExcluded.ToHashSet();

            foreach (var section in sections)
            {
                var option = new TrayExcludedSectionOption
                {
                    Id = section.Id,
                    Name = section.Name,
                    Icon = section.Icon,
                    IsExcluded = excludedSet.Contains(section.Id)
                };
                option.PropertyChanged += OnTrayExcludedSectionOptionChanged;
                TrayExcludedSections.Add(option);
            }

            _isInitializing = false;
        }

        private void OnTrayExcludedSectionOptionChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (_isInitializing || e.PropertyName != nameof(TrayExcludedSectionOption.IsExcluded)) return;

            App.ActiveConfig.Tray.RecentAppsExcludedSectionIds = TrayExcludedSections
                .Where(x => x.IsExcluded)
                .Select(x => x.Id)
                .ToList();
            AutoSave();
        }

        private void LoadFromActiveConfig()
        {
            _isInitializing = true;

            var cfg = App.ActiveConfig;

            // General
            SelectedStartingSection = StartingSectionOptions.FirstOrDefault(x => x.Value == cfg.General.DefaultStartingSectionId)
                                      ?? StartingSectionOptions.First();
            SelectedDefaultSort = SortOptions.FirstOrDefault(x => x.Value.Equals(cfg.General.DefaultSortOption, StringComparison.OrdinalIgnoreCase))
                                  ?? SortOptions.First();
            SelectedDefaultViewMode = ViewModeOptions.FirstOrDefault(x => x.Value == cfg.General.DefaultViewMode)
                                      ?? ViewModeOptions.First();
            SelectedGamePostLaunchAction = PostLaunchActionOptions.FirstOrDefault(x => x.Value == cfg.General.GamePostLaunchAction)
                                       ?? PostLaunchActionOptions.First();
            SelectedAppPostLaunchAction = PostLaunchActionOptions.FirstOrDefault(x => x.Value == cfg.General.AppPostLaunchAction)
                                       ?? PostLaunchActionOptions.First();
            SelectedBypassModifier = ModifierOptions.FirstOrDefault(x => x.Value == cfg.General.BypassLaunchActionModifier)
                                     ?? ModifierOptions.First();
            CloseToTray = cfg.General.CloseToTray;
            StartAtLogin = cfg.General.StartAtLogin;

            // Appearance
            ActiveTheme = string.IsNullOrWhiteSpace(cfg.Appearance.ActiveTheme) ? "ObsidianPurple" : cfg.Appearance.ActiveTheme;
            ActiveFontCommon = string.IsNullOrWhiteSpace(cfg.Appearance.ActiveFontCommon) ? "Segoe UI" : cfg.Appearance.ActiveFontCommon;
            ActiveFontPrimary = string.IsNullOrWhiteSpace(cfg.Appearance.ActiveFontPrimary) ? "Segoe UI" : cfg.Appearance.ActiveFontPrimary;
            EnableWindowEffects = cfg.Appearance.EnableWindowEffects;
            BlurIntensity = cfg.Appearance.BlurIntensity;
            DimOpacity = cfg.Appearance.DimOpacity;
            ImageRoundedCorners = cfg.Appearance.ImageRoundedCorners;
            CoverCornerRadius = cfg.Appearance.CoverCornerRadius;
            IconCornerRadius = cfg.Appearance.IconCornerRadius;

            // Directories
            DefaultAppsDir = cfg.Directories.DefaultAppsDir ?? string.Empty;
            DefaultCoversSourceDir = cfg.Directories.DefaultCoversSourceDir ?? string.Empty;
            DefaultIconsSourceDir = cfg.Directories.DefaultIconsSourceDir ?? string.Empty;
            DefaultBackgroundsSourceDir = cfg.Directories.DefaultBackgroundsSourceDir ?? string.Empty;

            // Backup
            EnableAutoBackup = cfg.Backup.EnableAutoBackup;
            AutoBackupFrequency = cfg.Backup.AutoBackupFrequency;
            BackupCustomDestination = cfg.Backup.BackupCustomDestination ?? string.Empty;

            // Tray
            ShowRecentApps = cfg.Tray.ShowRecentApps;
            MaxRecentApps = Math.Clamp(cfg.Tray.MaxRecentApps, TraySettings.MinItems, TraySettings.MaxItems);
            ShowSections = cfg.Tray.ShowSections;
            MaxSections = Math.Clamp(cfg.Tray.MaxSections, TraySettings.MinItems, TraySettings.MaxItems);
            ShowLibrary = cfg.Tray.ShowLibrary;
            ShowFavorites = cfg.Tray.ShowFavorites;
            ShowBoards = cfg.Tray.ShowBoards;
            ShowRelics = cfg.Tray.ShowRelics;
            ShowOpenZennPlay = cfg.Tray.ShowOpenZennPlay;
            ShowSettings = cfg.Tray.ShowSettings;

            // Advanced
            EnableLogging = cfg.Advanced.EnableLogging;

            _isInitializing = false;
        }

        private void AutoSave()
        {
            if (_isInitializing) return;
            ConfigServices.SaveConfig(App.ActiveConfig);
        }

        partial void OnSelectedTabChanged(BasicTabModel? value)
        {
            OnPropertyChanged(nameof(IsGeneralTab));
            OnPropertyChanged(nameof(IsAppearanceTab));
            OnPropertyChanged(nameof(IsDirectoriesTab));
            OnPropertyChanged(nameof(IsBackupTab));
            OnPropertyChanged(nameof(IsTrayTab));
            OnPropertyChanged(nameof(IsAdvancedTab));
        }

        // Auto-save hooks — General
        partial void OnSelectedStartingSectionChanged(SettingsOptionItem<int>? value)
        {
            if (_isInitializing || value == null) return;
            App.ActiveConfig.General.DefaultStartingSectionId = value.Value;
            AutoSave();
        }

        partial void OnSelectedDefaultSortChanged(SettingsOptionItem<string>? value)
        {
            if (_isInitializing || value == null) return;
            App.ActiveConfig.General.DefaultSortOption = value.Value;
            AutoSave();
        }

        partial void OnSelectedDefaultViewModeChanged(SettingsOptionItem<SectionViewModes>? value)
        {
            if (_isInitializing || value == null) return;
            App.ActiveConfig.General.DefaultViewMode = value.Value;
            AutoSave();
        }

        partial void OnSelectedGamePostLaunchActionChanged(SettingsOptionItem<PostLaunchActions>? value)
        {
            if (_isInitializing || value == null) return;
            App.ActiveConfig.General.GamePostLaunchAction = value.Value;
            AutoSave();
        }

        partial void OnSelectedAppPostLaunchActionChanged(SettingsOptionItem<PostLaunchActions>? value)
        {
            if (_isInitializing || value == null) return;
            App.ActiveConfig.General.AppPostLaunchAction = value.Value;
            AutoSave();
        }

        partial void OnSelectedBypassModifierChanged(SettingsOptionItem<Modifiers>? value)
        {
            if (_isInitializing || value == null) return;
            App.ActiveConfig.General.BypassLaunchActionModifier = value.Value;
            AutoSave();
        }

        partial void OnCloseToTrayChanged(bool value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.General.CloseToTray = value;
            AutoSave();
        }

        partial void OnStartAtLoginChanged(bool value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.General.StartAtLogin = value;
            AutoSave();
        }

        // Auto-save hooks — Appearance
        partial void OnActiveThemeChanged(string value)
        {
            if (_isInitializing || string.IsNullOrWhiteSpace(value)) return;
            App.ActiveConfig.Appearance.ActiveTheme = value;
            ThemeManager.SetColorScheme(value);
            AutoSave();
        }

        partial void OnActiveFontCommonChanged(string value)
        {
            if (_isInitializing || string.IsNullOrWhiteSpace(value)) return;
            App.ActiveConfig.Appearance.ActiveFontCommon = value;
            AutoSave();
        }

        partial void OnActiveFontPrimaryChanged(string value)
        {
            if (_isInitializing || string.IsNullOrWhiteSpace(value)) return;
            App.ActiveConfig.Appearance.ActiveFontPrimary = value;
            AutoSave();
        }

        partial void OnEnableWindowEffectsChanged(bool value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Appearance.EnableWindowEffects = value;
            AutoSave();
        }

        partial void OnBlurIntensityChanged(int value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Appearance.BlurIntensity = value;
            AutoSave();
        }

        partial void OnDimOpacityChanged(double value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Appearance.DimOpacity = value;
            AutoSave();
        }

        partial void OnImageRoundedCornersChanged(bool value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Appearance.ImageRoundedCorners = value;
            AutoSave();
        }

        partial void OnCoverCornerRadiusChanged(int value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Appearance.CoverCornerRadius = value;
            AutoSave();
        }

        partial void OnIconCornerRadiusChanged(int value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Appearance.IconCornerRadius = value;
            AutoSave();
        }

        // Auto-save hooks — Directories
        partial void OnDefaultAppsDirChanged(string value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Directories.DefaultAppsDir = value;
            AutoSave();
        }

        partial void OnDefaultCoversSourceDirChanged(string value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Directories.DefaultCoversSourceDir = value;
            AutoSave();
        }

        partial void OnDefaultIconsSourceDirChanged(string value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Directories.DefaultIconsSourceDir = value;
            AutoSave();
        }

        partial void OnDefaultBackgroundsSourceDirChanged(string value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Directories.DefaultBackgroundsSourceDir = value;
            AutoSave();
        }

        // Auto-save hooks — Backup
        partial void OnEnableAutoBackupChanged(bool value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Backup.EnableAutoBackup = value;
            AutoSave();
        }

        partial void OnAutoBackupFrequencyChanged(double value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Backup.AutoBackupFrequency = value;
            AutoSave();
        }

        partial void OnBackupCustomDestinationChanged(string value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Backup.BackupCustomDestination = value;
            AutoSave();
        }

        // Auto-save hooks — Tray
        partial void OnShowRecentAppsChanged(bool value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Tray.ShowRecentApps = value;
            AutoSave();
        }

        partial void OnMaxRecentAppsChanged(int value)
        {
            int clamped = Math.Clamp(value, TraySettings.MinItems, TraySettings.MaxItems);
            if (clamped != value)
            {
                MaxRecentApps = clamped;
                return;
            }
            if (_isInitializing) return;
            App.ActiveConfig.Tray.MaxRecentApps = clamped;
            AutoSave();
        }

        partial void OnShowSectionsChanged(bool value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Tray.ShowSections = value;
            AutoSave();
        }

        partial void OnMaxSectionsChanged(int value)
        {
            int clamped = Math.Clamp(value, TraySettings.MinItems, TraySettings.MaxItems);
            if (clamped != value)
            {
                MaxSections = clamped;
                return;
            }
            if (_isInitializing) return;
            App.ActiveConfig.Tray.MaxSections = clamped;
            AutoSave();
        }

        partial void OnShowLibraryChanged(bool value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Tray.ShowLibrary = value;
            AutoSave();
        }

        partial void OnShowFavoritesChanged(bool value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Tray.ShowFavorites = value;
            AutoSave();
        }

        partial void OnShowBoardsChanged(bool value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Tray.ShowBoards = value;
            AutoSave();
        }

        partial void OnShowRelicsChanged(bool value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Tray.ShowRelics = value;
            AutoSave();
        }

        partial void OnShowOpenZennPlayChanged(bool value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Tray.ShowOpenZennPlay = value;
            AutoSave();
        }

        partial void OnShowSettingsChanged(bool value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Tray.ShowSettings = value;
            AutoSave();
        }

        // Auto-save hooks — Advanced
        partial void OnEnableLoggingChanged(bool value)
        {
            if (_isInitializing) return;
            App.ActiveConfig.Advanced.EnableLogging = value;
            AutoSave();
        }

        // Folder Browsing Commands
        private async Task<string?> PickFolderAsync(string title)
        {
            if (StorageProvider == null) return null;

            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = title,
                AllowMultiple = false
            });

            return folders.FirstOrDefault()?.TryGetLocalPath();
        }

        [RelayCommand]
        private async Task BrowseDefaultAppsDirAsync()
        {
            var path = await PickFolderAsync("Select Default Apps Directory");
            if (!string.IsNullOrWhiteSpace(path)) DefaultAppsDir = path;
        }

        [RelayCommand]
        private async Task BrowseDefaultCoversDirAsync()
        {
            var path = await PickFolderAsync("Select Default Covers Source Directory");
            if (!string.IsNullOrWhiteSpace(path)) DefaultCoversSourceDir = path;
        }

        [RelayCommand]
        private async Task BrowseDefaultIconsDirAsync()
        {
            var path = await PickFolderAsync("Select Default Icons Source Directory");
            if (!string.IsNullOrWhiteSpace(path)) DefaultIconsSourceDir = path;
        }

        [RelayCommand]
        private async Task BrowseDefaultBackgroundsDirAsync()
        {
            var path = await PickFolderAsync("Select Default Backgrounds Source Directory");
            if (!string.IsNullOrWhiteSpace(path)) DefaultBackgroundsSourceDir = path;
        }

        [RelayCommand]
        private async Task BrowseBackupDestinationAsync()
        {
            var path = await PickFolderAsync("Select Backup Destination Folder");
            if (!string.IsNullOrWhiteSpace(path)) BackupCustomDestination = path;
        }
    }
}

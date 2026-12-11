using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using zennplay_launcher.Models;
using zennplay_launcher.ViewModels;
using zennplay_launcher.Views;

namespace zennplay_launcher.Services
{
    public sealed class TrayIconService : IDisposable
    {
        private readonly IClassicDesktopStyleApplicationLifetime _desktop;
        private readonly MainViewModel _mainViewModel;
        private readonly AppLaunchService _launchService = new();
        private readonly TrayIcon _trayIcon;
        private Bitmap? _appMenuIcon;

        private bool _isRebuilding;
        private bool _disposed;

        public TrayIconService(IClassicDesktopStyleApplicationLifetime desktop, MainViewModel mainViewModel)
        {
            _desktop = desktop;
            _mainViewModel = mainViewModel;

            _trayIcon = new TrayIcon
            {
                ToolTipText = "ZennPlay",
                IsVisible = true,
                Menu = new NativeMenu()
            };

            LoadIcon();
            _trayIcon.Clicked += OnTrayIconClicked;

            AppLibraryService.Instance.Changed += OnDataOrConfigChanged;
            App.ActiveConfig.Tray.PropertyChanged += OnTraySettingsChanged;

            RebuildMenu();
        }

        private void LoadIcon()
        {
            try
            {
                var uri = new Uri("avares://zennplay-launcher/Assets/zenn-icon.ico");
                using var stream = AssetLoader.Open(uri);
                _trayIcon.Icon = new WindowIcon(stream);

                using var menuIconStream = AssetLoader.Open(uri);
                _appMenuIcon = Bitmap.DecodeToWidth(menuIconStream, 32);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to load tray icon: {ex.Message}");
            }
        }

        private void OnTrayIconClicked(object? sender, EventArgs e)
        {
            BringMainWindowToFront();
        }

        private void OnDataOrConfigChanged(object? sender, EventArgs e)
        {
            ScheduleRebuild();
        }

        private void OnTraySettingsChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (_isRebuilding) return;
            ScheduleRebuild();
        }

        private void ScheduleRebuild()
        {
            if (_disposed) return;

            if (Dispatcher.UIThread.CheckAccess())
            {
                RebuildMenu();
            }
            else
            {
                Dispatcher.UIThread.Post(RebuildMenu);
            }
        }

        public void RebuildMenu()
        {
            if (_disposed || _isRebuilding) return;
            _isRebuilding = true;

            try
            {
                var cfg = App.ActiveConfig.Tray;
                var sections = AppLibraryService.Instance.Sections;
                var apps = AppLibraryService.Instance.All;

                // Bersihkan ID section yang sudah dihapus dari config (hanya setelah sections termuat)
                var validSectionIds = sections.Select(s => s.Id).ToHashSet();
                var excludedList = cfg.RecentAppsExcludedSectionIds ?? new List<Guid>();
                if (sections.Count > 0 && excludedList.Count > 0)
                {
                    var cleaned = excludedList.Where(validSectionIds.Contains).Distinct().ToList();
                    if (cleaned.Count != excludedList.Count)
                    {
                        cfg.RecentAppsExcludedSectionIds = cleaned;
                        ConfigServices.SaveConfig(App.ActiveConfig);
                        excludedList = cleaned;
                    }
                }
                var excludedSet = excludedList.Where(validSectionIds.Contains).ToHashSet();

                var menu = new NativeMenu();

                // 1. Recent Apps
                var recentItems = new List<NativeMenuItemBase>();
                if (cfg.ShowRecentApps)
                {
                    int maxRecent = Math.Clamp(cfg.MaxRecentApps, TraySettings.MinItems, TraySettings.MaxItems);
                    var recentApps = apps
                        .Where(a => !a.IsDeleted
                                    && a.LastLaunched.HasValue
                                    && !a.SectionIds.Any(excludedSet.Contains))
                        .OrderByDescending(a => a.LastLaunched!.Value)
                        .ThenBy(a => a.Title, StringComparer.CurrentCultureIgnoreCase)
                        .Take(maxRecent)
                        .ToList();

                    foreach (var app in recentApps)
                    {
                        var capturedApp = app;
                        var icon = ImageCacheService.GetOrLoad(capturedApp.IconPath, 32)
                                   ?? FaIconBitmapRenderer.Render(capturedApp.IsGame ? "gamepad" : "cube", 32);
                        recentItems.Add(CreateMenuItem(
                            capturedApp.Title,
                            icon,
                            () => _ = _launchService.LaunchPrimaryActionAsync(capturedApp)));
                    }
                }
                AppendGroup(menu, recentItems);

                // 2. Sections
                var sectionItems = new List<NativeMenuItemBase>();
                if (cfg.ShowSections)
                {
                    int maxSections = Math.Clamp(cfg.MaxSections, TraySettings.MinItems, TraySettings.MaxItems);
                    foreach (var section in sections.Take(maxSections))
                    {
                        var capturedSectionId = section.Id;
                        sectionItems.Add(CreateMenuItem(
                            section.Name,
                            FaIconBitmapRenderer.Render(section.Icon, 32),
                            () =>
                            {
                                BringMainWindowToFront();
                                _mainViewModel.NavigateToSection(capturedSectionId);
                            }));
                    }
                }
                AppendGroup(menu, sectionItems);

                // 3. Static Tabs
                var staticItems = new List<NativeMenuItemBase>();
                var tabIcons = SidebarTabsList.DefaultTabs
                    .ToDictionary(t => t.Id, t => t.Icon, StringComparer.OrdinalIgnoreCase);
                AddStaticTabIfEnabled(staticItems, cfg.ShowLibrary, "Library", "library", tabIcons);
                AddStaticTabIfEnabled(staticItems, cfg.ShowFavorites, "Favorites", "favorites", tabIcons);
                AddStaticTabIfEnabled(staticItems, cfg.ShowBoards, "Boards", "boards", tabIcons);
                AddStaticTabIfEnabled(staticItems, cfg.ShowRelics, "Relics", "relics", tabIcons);
                AppendGroup(menu, staticItems);

                // 4. Actions (Exit selalu tampil)
                var actionItems = new List<NativeMenuItemBase>();
                if (cfg.ShowOpenZennPlay)
                {
                    actionItems.Add(CreateMenuItem("Open ZennPlay", _appMenuIcon, () => BringMainWindowToFront()));
                }

                if (cfg.ShowSettings)
                {
                    actionItems.Add(CreateMenuItem(
                        "Settings",
                        FaIconBitmapRenderer.Render("gear", 32),
                        () => BringMainWindowToFront(() => _mainViewModel.OpenSettingsCommand.Execute(null))));
                }

                actionItems.Add(CreateMenuItem("Exit", null, App.RequestExit));

                AppendGroup(menu, actionItems);

                _trayIcon.Menu = menu;
            }
            finally
            {
                _isRebuilding = false;
            }
        }

        private static NativeMenuItem CreateMenuItem(string header, Bitmap? icon, Action onClick)
        {
            var item = new NativeMenuItem(header)
            {
                Icon = icon
            };
            item.Click += (_, _) => onClick();
            return item;
        }

        private void AddStaticTabIfEnabled(
            List<NativeMenuItemBase> target,
            bool enabled,
            string header,
            string tabId,
            Dictionary<string, string?> tabIcons)
        {
            if (!enabled) return;

            tabIcons.TryGetValue(tabId, out var iconKey);
            target.Add(CreateMenuItem(
                header,
                FaIconBitmapRenderer.Render(iconKey, 32),
                () =>
                {
                    BringMainWindowToFront();
                    _mainViewModel.NavigateToStaticTab(tabId);
                }));
        }

        private static void AppendGroup(NativeMenu menu, List<NativeMenuItemBase> items)
        {
            if (items.Count == 0) return;

            if (menu.Items.Count > 0)
            {
                menu.Items.Add(new NativeMenuItemSeparator());
            }

            foreach (var item in items)
            {
                menu.Items.Add(item);
            }
        }

        private void BringMainWindowToFront(Action? afterShown = null)
        {
            void ShowAction()
            {
                var window = _desktop.MainWindow;
                if (window is MainWindow mainWindow)
                {
                    mainWindow.RestoreAndFocus();
                }
                else if (window != null)
                {
                    if (window.WindowState == WindowState.Minimized)
                        window.WindowState = WindowState.Normal;

                    window.Show();
                    window.Activate();
                }

                afterShown?.Invoke();
            }

            if (Dispatcher.UIThread.CheckAccess())
                ShowAction();
            else
                Dispatcher.UIThread.Post(ShowAction);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            AppLibraryService.Instance.Changed -= OnDataOrConfigChanged;
            App.ActiveConfig.Tray.PropertyChanged -= OnTraySettingsChanged;
            _trayIcon.Clicked -= OnTrayIconClicked;
            _trayIcon.IsVisible = false;
            _trayIcon.Dispose();
            _appMenuIcon?.Dispose();
            _appMenuIcon = null;
        }
    }
}

using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Metadata;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using zennplay_launcher.Models;
using zennplay_launcher.Services;
using zennplay_launcher.Services.Messages;
using zennplay_launcher.Services.Repositories;
using zennplay_launcher.Themes;
using zennplay_launcher.Views;
using zennplay_launcher.Views.Controls;

namespace zennplay_launcher.ViewModels
{
    public partial class SectionViewModel : ViewModelBase, 
        IRecipient<AppStartedMessage>, IRecipient<AppExitedMessage>
    {
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsNoAppInfoVisible))]
        private bool _isViewingDetail = false;

        [ObservableProperty] private SectionModel _currentSection = new();
        private readonly IDialogService _dialogService = new DialogService();

        // Properti untuk menampung apps
        private readonly SectionRepository _sectionRepo = new();
        private CancellationTokenSource? _searchCts;
        private readonly AppLaunchService _launchService = new();

        public void Receive(AppStartedMessage m) => RefreshIfMine(m.AppId);
        public void Receive(AppExitedMessage m) => RefreshIfMine(m.AppId);

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsNoAppInfoVisible))]
        private ObservableCollection<AppModel> _displayedApps = [];

        public bool IsNoAppInfoVisible => !IsViewingDetail && DisplayedApps.Count == 0;

        [ObservableProperty] private ObservableCollection<SectionModel> _allSections = [];
        [ObservableProperty] private ObservableCollection<AppActionModel> _activeAppActions = [];

        public bool HasActions => ActiveAppActions.Count > 0;

        // Properti pencarian
        [ObservableProperty] private string _searchQuery = string.Empty;

        // App yang sedang aktif ditampilkan di Detail Panel / Properties (selalu tunggal)
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsCoverAvailable))]
        private AppModel? _activeApp;

        // Daftar app yang sedang diseleksi (siap untuk multi-selection & operasi massal)
        public ObservableCollection<AppModel> SelectedApps { get; } = [];

        // Properti untuk menampung sort by
        [ObservableProperty]
        private ObservableCollection<UISortCriteriaModel> _sortByCriterias = new(UISortByList.UISortBy);

        // Properti sort by terpilih
        [ObservableProperty] private UISortCriteriaModel? _selectedSortBy;

        // Properti untuk menampung sort by
        [ObservableProperty]
        private ObservableCollection<UISortCriteriaModel> _sortDirections = new(UISortDirectionList.UISortDirection);

        // Properti Asc/Desc terpilih
        [ObservableProperty] private UISortCriteriaModel? _selectedSortDirection;

        // Properti untuk menampung view modes
        [ObservableProperty]
        private ObservableCollection<BasicTabModel> _appViewModes = new(AppViewModesList.AppViewModes);

        // Active static view mode
        [ObservableProperty]
        private BasicTabModel? _selectedViewMode;

        // Properti pembantu untuk binding IsVisible
        public bool IsGridMode => SelectedViewMode?.Id == "grid";
        public bool IsListMode => SelectedViewMode?.Id == "list";
        public bool IsPanelMode => SelectedViewMode?.Id == "panel";
        public bool IsCoverAvailable =>
            ActiveApp?.CoverPath != null && File.Exists(ActiveApp.CoverPath);

        public Guid SectionId => CurrentSection.Id;
        public string SectionName => CurrentSection.Name;

        public SectionViewModel() 
        {
            string defaultModeId = App.ActiveConfig.General.DefaultViewMode switch
            {
                SectionViewModes.ListView => "list",
                SectionViewModes.PanelView => "panel",
                _ => "grid"
            };
            SelectedViewMode = AppViewModes.FirstOrDefault(m => m.Id == defaultModeId) ?? AppViewModes.First();

            AppSortBy defaultSort = App.ActiveConfig.General.DefaultSortOption?.ToLowerInvariant() switch
            {
                "release_date" => AppSortBy.ReleaseDate,
                "user_rating" => AppSortBy.UserRating,
                "created_at" => AppSortBy.CreatedAt,
                "last_launched" => AppSortBy.LastLaunched,
                _ => AppSortBy.Title
            };
            SelectedSortBy = SortByCriterias.FirstOrDefault(c => c.CriteriaId.Equals(defaultSort)) ?? SortByCriterias.FirstOrDefault();

            SelectedSortDirection = SortDirections.FirstOrDefault();
            DisplayedApps.CollectionChanged += OnDisplayedAppsCollectionChanged;
            InitializeSectionsSubscription();
        }

        public SectionViewModel(SectionModel section)
        {
            CurrentSection = section;
            InitializeSectionsSubscription();
            _ = LoadAppsAsync();
        }

        private void InitializeSectionsSubscription()
        {
            _ = LoadAllSectionsAsync();
            WeakReferenceMessenger.Default.RegisterAll(this);
            WeakReferenceMessenger.Default.Register<SectionsUpdatedMessage>(this, async (_, _) =>
            {
                await LoadAllSectionsAsync();
            });
            AppLibraryService.Instance.Changed += OnLibraryChanged;
        }

        private void OnLibraryChanged(object? sender, EventArgs e)
        {
            if (Dispatcher.UIThread.CheckAccess())
            {
                ApplyView();
            }
            else
            {
                Dispatcher.UIThread.Post(ApplyView);
            }
        }

        private void OnDisplayedAppsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            OnPropertyChanged(nameof(IsNoAppInfoVisible));
        }

        public async Task LoadAllSectionsAsync()
        {
            var sections = await _sectionRepo.GetAllSectionsAsync();
            AllSections = new ObservableCollection<SectionModel>(sections);
        }

        partial void OnCurrentSectionChanged(SectionModel value)
        {
            if (value != null && value.Id != Guid.Empty)
            {
                if (AppLibraryService.Instance.All.Count == 0)
                {
                    _ = LoadAppsAsync();
                }
                else
                {
                    ApplyView();
                }
            }
        }

        private void ApplyView()
        {
            var activeId = ActiveApp?.Id;
            var selectedIds = SelectedApps.Select(a => a.Id).ToHashSet();

            IEnumerable<AppModel> q = AppLibraryService.Instance.InSection(SectionId);

            var query = SearchQuery?.Trim();
            if (!string.IsNullOrWhiteSpace(query))
            {
                q = q.Where(a =>
                    a.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrWhiteSpace(a.SortingTitle) && a.SortingTitle.Contains(query, StringComparison.OrdinalIgnoreCase)));
            }

            var by = SelectedSortBy != null ? (AppSortBy)SelectedSortBy.CriteriaId : AppSortBy.Title;
            var dir = SelectedSortDirection != null ? (SortDirection)SelectedSortDirection.CriteriaId : SortDirection.Ascending;

            q = AppLibraryService.Sort(q, by, dir, pinnedFirst: true);

            DisplayedApps = new ObservableCollection<AppModel>(q);
            OnPropertyChanged(nameof(IsNoAppInfoVisible));

            if (activeId.HasValue)
                ActiveApp = DisplayedApps.FirstOrDefault(a => a.Id == activeId.Value);

            SelectedApps.Clear();
            foreach (var app in DisplayedApps.Where(a => selectedIds.Contains(a.Id)))
            {
                SelectedApps.Add(app);
            }
        }

        public async Task LoadAppsAsync()
        {
            await AppLibraryService.Instance.ReloadAsync(notify: false);
            ApplyView();
        }

        partial void OnSearchQueryChanged(string value)
        {
            _searchCts?.Cancel();
            _searchCts?.Dispose();
            _searchCts = new CancellationTokenSource();
            var token = _searchCts.Token;

            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(150, token);
                    if (!token.IsCancellationRequested)
                    {
                        await Dispatcher.UIThread.InvokeAsync(ApplyView);
                    }
                }
                catch (OperationCanceledException)
                {
                    // Debounce cancelled by newer keystroke
                }
            }, token);
        }

        partial void OnActiveAppChanged(AppModel? value)
        {
            if (value == null)
            {
                IsViewingDetail = false;

                ActiveAppActions.Clear();
                OnPropertyChanged(nameof(HasActions));
                OnPropertyChanged(nameof(IsCoverAvailable));
                return;
            }

            Debug.WriteLine($"Active game: {value.Title}");
            _ = LoadActiveAppActionsAsync(value);
        }

        private async Task LoadActiveAppActionsAsync(AppModel app)
        {
            var actions = await AppLibraryService.Instance.GetAppActionsAsync(app.Id);
            if (ActiveApp?.Id == app.Id)
            {
                ActiveAppActions.Clear();
                foreach (var action in actions)
                {
                    ActiveAppActions.Add(action);
                }
                OnPropertyChanged(nameof(HasActions));
                OnPropertyChanged(nameof(IsCoverAvailable));
            }
        }

        partial void OnSelectedSortByChanged(UISortCriteriaModel? value) => ApplyView();
        partial void OnSelectedSortDirectionChanged(UISortCriteriaModel? value) => ApplyView();

        partial void OnSelectedViewModeChanged(BasicTabModel? value)
        {
            // Beritahu UI untuk mengevaluasi ulang ketiga properti boolean
            OnPropertyChanged(nameof(IsGridMode));
            OnPropertyChanged(nameof(IsListMode));
            OnPropertyChanged(nameof(IsPanelMode));
        }

        [RelayCommand]
        private async Task AddAppAsync()
        {
            Guid? resultAppId = await _dialogService.ShowNewAppSelectionAsync(SectionId);

            if (resultAppId == Guid.Empty) return;

            if (resultAppId.HasValue)
            {
                await _dialogService.ShowAppPropertiesAsync(resultAppId.Value, isNew: true, SectionId);
            }
        }

        [RelayCommand]
        private async Task EditAppAsync(AppModel? app)
        {
            if (app == null) return;

            bool isSaved = await _dialogService.ShowAppPropertiesAsync(app.Id, isNew: false, SectionId);
            if (isSaved && ActiveApp != null)
            {
                await LoadActiveAppActionsAsync(ActiveApp);
            }
        }

        public void SelectForContext(AppModel app)
        {
            if (!SelectedApps.Any(a => a.Id == app.Id))
            {
                SelectedApps.Clear();
                SelectedApps.Add(app);
            }
        }

        private List<AppModel> ResolveTargetApps(AppModel? fallback = null)
        {
            if (SelectedApps.Count > 0)
            {
                if (fallback == null || SelectedApps.Any(a => a.Id == fallback.Id))
                    return SelectedApps.ToList();
            }

            if (fallback != null) return [fallback];
            if (ActiveApp != null) return [ActiveApp];
            return [];
        }

        [RelayCommand]
        private async Task AddSelectedAppsToSectionAsync(SectionModel? section)
        {
            if (section == null) return;
            var targets = ResolveTargetApps();
            if (targets.Count == 0) return;

            foreach (var app in targets)
            {
                await AppLibraryService.Instance.AssignAppToSectionAsync(app.Id, section.Id);
            }
        }

        [RelayCommand]
        private async Task MoveSelectedAppsToSectionAsync(SectionModel? section)
        {
            if (section == null || section.Id == SectionId) return;
            var targets = ResolveTargetApps();
            if (targets.Count == 0) return;

            foreach (var app in targets)
            {
                await AppLibraryService.Instance.MoveAppBetweenSectionsAsync(app.Id, SectionId, section.Id);
            }
        }

        [RelayCommand]
        private void ShowAppDetail(AppModel? app)
        {
            if (app == null) return;
            ActiveApp = app;
            IsViewingDetail = true;
        }

        [RelayCommand]
        private void BackToList()
        {
            IsViewingDetail = false;
        }

        private async Task RefreshIfMine(Guid appId)
        {
            if (!DisplayedApps.Any(a => a.Id == appId)) return;
            await Dispatcher.UIThread.InvokeAsync(ApplyView);
        }

        [RelayCommand]
        private async Task LaunchAppAsync(AppModel? app)
        {
            if (app == null) return;

            bool bypass = MainWindow.IsBypassModifierPressed();
            await _launchService.LaunchPrimaryActionAsync(app, bypass);
        }

        [RelayCommand]
        private async Task LaunchActionAsync(AppActionModel? action)
        {
            if (action == null || string.IsNullOrWhiteSpace(action.Target)) return;

            var app = ActiveApp?.Id == action.AppId
                ? ActiveApp
                : DisplayedApps.FirstOrDefault(a => a.Id == action.AppId);

            await LaunchActionInternalAsync(action, app);
        }

        private async Task LaunchActionInternalAsync(AppActionModel action, AppModel? app)
        {
            bool bypass = MainWindow.IsBypassModifierPressed();
            await _launchService.LaunchActionAsync(action, app, bypass);
        }

        [RelayCommand]
        private async Task PinAppAsync(AppModel? app)
        {
            var targets = ResolveTargetApps(app);
            if (targets.Count == 0) return;

            foreach (var target in targets)
            {
                await AppLibraryService.Instance.SetPinnedAsync(target.Id, !target.IsPinned);
            }
        }

        [RelayCommand]
        private static void OpenAppFolder(AppModel? app)
        {
            if (app != null && app.AppDir != null)
            {
                DirectoryService.OpenDirectory(app.AppDir);
            }
        }

        [RelayCommand]
        private async Task SoftDeleteAppAsync(AppModel? app)
        {
            var targets = ResolveTargetApps(app);
            if (targets.Count == 0) return;

            string message = targets.Count == 1
                ? $"Are you sure you want to remove \"{targets[0].Title}\" from your library?"
                : $"Are you sure you want to remove {targets.Count} selected apps/games from your library?";

            bool confirmed = await _dialogService.ShowConfirmAsync(
                title: "Remove App/Game",
                message: message,
                action: "Delete",
                showCancel: true,
                cancel: "Cancel"
            );

            if (!confirmed) return;

            foreach (var target in targets)
            {
                await AppLibraryService.Instance.SoftDeleteAppAsync(target.Id);
            }
        }

        [RelayCommand]
        private async Task HardDeleteAppAsync(AppModel? app)
        {
            var targets = ResolveTargetApps(app);
            if (targets.Count == 0) return;

            string message = targets.Count == 1
                ? $"Are you sure you want to remove \"{targets[0].Title}\" from your library?"
                : $"Are you sure you want to permanently remove {targets.Count} selected apps/games from your library?";

            bool confirmed = await _dialogService.ShowConfirmAsync(
                title: "Remove from Library",
                message: message,
                action: "Delete",
                showCancel: true,
                cancel: "Cancel"
            );

            if (!confirmed) return;

            foreach (var target in targets)
            {
                await AppLibraryService.Instance.HardDeleteAppAsync(target.Id);
            }
        }
    }
}
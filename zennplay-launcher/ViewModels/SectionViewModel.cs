using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Metadata;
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
        private readonly AppRepository _appRepo = new();
        private readonly SectionRepository _sectionRepo = new();
        private readonly LaunchSessionRepository _launchSessionRepo = new();
        private CancellationTokenSource? _searchCts;
        private readonly AppLaunchService _launchService = new();

        public void Receive(AppStartedMessage m) => RefreshIfMine(m.AppId);
        public void Receive(AppExitedMessage m) => RefreshIfMine(m.AppId);

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsNoAppInfoVisible))]
        private ObservableCollection<AppModel> _displayedApps = [];

        public bool IsNoAppInfoVisible => !IsViewingDetail && DisplayedApps.Count == 0;

        [ObservableProperty] private ObservableCollection<SectionModel> _allSections = [];
        [ObservableProperty] private ObservableCollection<AppActionModel> _selectedAppActions = [];

        public bool HasActions => SelectedAppActions.Count > 0;

        // Properti pencarian
        [ObservableProperty] private string _searchQuery = string.Empty;

        // Properti app terpilih
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsCoverAvailable))]
        private AppModel? _selectedApp;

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
            SelectedApp?.CoverPath != null && File.Exists(SelectedApp.CoverPath);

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
                _ = LoadAppsAsync();
            }
        }

        public async Task LoadAppsAsync()
        {
            var selectedId = SelectedApp?.Id;

            AppSortBy currentSortBy = AppSortBy.Title;
            SortDirection currentSortDirection = SortDirection.Ascending;
            if (SelectedSortBy != null) currentSortBy = (AppSortBy)SelectedSortBy.CriteriaId;
            if (SelectedSortDirection != null) currentSortDirection = (SortDirection)SelectedSortDirection.CriteriaId;

            var criteria = new AppFilterCriteria
            {
                SectionIds = new List<Guid> { SectionId },
                SearchQuery = SearchQuery,
                SortBy = currentSortBy,
                SortDirection = currentSortDirection
            };

            IEnumerable<AppModel> apps = await _appRepo.GetAppsFilteredAsync(criteria);
            var sortedApps = apps.OrderByDescending(a => a.IsPinned);

            DisplayedApps = new ObservableCollection<AppModel>(sortedApps);

            if (selectedId.HasValue)
            {
                SelectedApp = DisplayedApps.FirstOrDefault(a => a.Id == selectedId.Value);
            }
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
                        await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(LoadAppsAsync);
                    }
                }
                catch (OperationCanceledException)
                {
                    // Debounce cancelled by newer keystroke
                }
            }, token);
        }

        partial void OnSelectedAppChanged(AppModel? value)
        {
            if (value == null)
            {
                SelectedAppActions.Clear();
                OnPropertyChanged(nameof(HasActions));
                OnPropertyChanged(nameof(IsCoverAvailable));
                return;
            }

            Debug.WriteLine($"Selected game: {value.Title}");
            _ = LoadSelectedAppActionsAsync(value);
        }

        private async Task LoadSelectedAppActionsAsync(AppModel app)
        {
            var actions = await _appRepo.GetAppActionsAsync(app.Id);
            if (SelectedApp?.Id == app.Id)
            {
                SelectedAppActions.Clear();
                foreach (var action in actions)
                {
                    SelectedAppActions.Add(action);
                }
                OnPropertyChanged(nameof(HasActions));
            }
        }

        partial void OnSelectedSortByChanged(UISortCriteriaModel? value)
        {
            _ = LoadAppsAsync();
        }

        partial void OnSelectedSortDirectionChanged(UISortCriteriaModel? value)
        {
            _ = LoadAppsAsync();
        }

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
                bool isSaved = await _dialogService.ShowAppPropertiesAsync(resultAppId.Value, isNew: true, SectionId);
                await LoadAppsAsync();
            }
            else
            {
                await LoadAppsAsync();
            }
        }

        [RelayCommand]
        private async Task EditAppAsync(AppModel? app)
        {
            if (app == null) return;

            bool isSaved = await _dialogService.ShowAppPropertiesAsync(app.Id, isNew: false, SectionId);
            if (isSaved)
            {
                await LoadAppsAsync();
                if (SelectedApp != null)
                {
                    await LoadSelectedAppActionsAsync(SelectedApp);
                }
            }
        }

        [RelayCommand]
        private void ShowAppDetail(AppModel? app)
        {
            if (app == null) return;
            SelectedApp = app;
            IsViewingDetail = true;
        }

        [RelayCommand]
        private void BackToList()
        {
            IsViewingDetail = false;
        }

        private void RefreshIfMine(Guid appId)
        {
            if (!DisplayedApps.Any(a => a.Id == appId)) return;
            Avalonia.Threading.Dispatcher.UIThread.Post(async () => await LoadAppsAsync());
        }

        [RelayCommand]
        private async Task LaunchAppAsync(AppModel? app)
        {
            if (app == null) return;

            var actions = await _appRepo.GetAppActionsAsync(app.Id);
            var primaryAction = actions.FirstOrDefault();

            if (primaryAction == null || string.IsNullOrWhiteSpace(primaryAction.Target))
            {
                Debug.WriteLine($"No launchable action found for '{app.Title}'.");
                return;
            }

            await LaunchActionInternalAsync(primaryAction, app);
        }

        [RelayCommand]
        private async Task LaunchActionAsync(AppActionModel? action)
        {
            if (action == null || string.IsNullOrWhiteSpace(action.Target)) return;

            var app = SelectedApp?.Id == action.AppId
                ? SelectedApp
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
            if (app == null) return;
            bool isPinned = app.IsPinned;
            if (!isPinned)
            {
                app.IsPinned = true;
            }
            else
            {
                app.IsPinned = false;
            }

            await _appRepo.UpdateAppAsync(app);
            await LoadAppsAsync();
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
            if (app == null) return;

            bool confirmed = await _dialogService.ShowConfirmAsync(
                title: "Remove App/Game",
                message: $"Are you sure you want to remove \"{app.Title}\" from your library?",
                action: "Delete",
                showCancel: true,
                cancel: "Cancel"
            );

            if (!confirmed) return;

            await _appRepo.SoftDeleteAppAsync(app.Id);
            await LoadAppsAsync();
        }

        [RelayCommand]
        private async Task HardDeleteAppAsync(AppModel? app)
        {
            if (app == null) return;

            bool confirmed = await _dialogService.ShowConfirmAsync(
                title: "Remove from Library",
                message: $"Are you sure you want to remove \"{app.Title}\" from your library?",
                action: "Delete",
                showCancel: true,
                cancel: "Cancel"
            );

            if (!confirmed) return;

            await _appRepo.HardDeleteAppAsync(app.Id);
            await LoadAppsAsync();
        }
    }
}
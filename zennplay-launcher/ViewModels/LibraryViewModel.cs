using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using zennplay_launcher.Models;
using zennplay_launcher.Services;
using zennplay_launcher.Services.Messages;
using zennplay_launcher.Services.Repositories;

namespace zennplay_launcher.ViewModels
{
    public partial class LibraryFilterOption : ObservableObject
    {
        private readonly Action _onChanged;

        public Guid Id { get; }
        public string Name { get; }

        [ObservableProperty] private bool _isChecked;

        public LibraryFilterOption(Guid id, string name, Action onChanged)
        {
            Id = id;
            Name = name;
            _onChanged = onChanged;
        }

        partial void OnIsCheckedChanged(bool value) => _onChanged();
    }

    public partial class LibraryAppRow : ObservableObject
    {
        public AppModel App { get; }
        public Guid? SectionId { get; }
        public string SectionName { get; }

        public string Title => App.Title;
        public string? IconPath => App.IconPath;
        public bool IsPinned => App.IsPinned;
        public DateTime? LastLaunched => App.LastLaunched;
        public int LaunchTimes => App.LaunchTimes;
        public int UserRating => App.UserRating;
        public string ReleaseDateDisplay => App.ReleaseDate ?? "-";
        public string LastLaunchedDisplay => App.LastLaunched?.ToString("yyyy-MM-dd HH:mm") ?? "-";
        public string AppDirDisplay => string.IsNullOrWhiteSpace(App.AppDir) ? "—" : App.AppDir;
        public string LaunchTimesDisplay => App.LaunchTimes.ToString();
        public string CompletionStatusDisplay => string.IsNullOrWhiteSpace(App.CompletionStatus) ? "—" : App.CompletionStatus;

        public LibraryAppRow(AppModel app, Guid? sectionId, string sectionName)
        {
            App = app;
            SectionId = sectionId;
            SectionName = sectionName;
        }
    }

    public partial class LibrarySectionGroup : ObservableObject
    {
        public SectionModel? Section { get; }
        public Guid? SectionId => Section?.Id;
        public string HeaderTitle => Section?.Name ?? "Unassigned";
        public string IconKey => Section == null ? "box" : (string.IsNullOrWhiteSpace(Section.Icon) ? "folder" : Section.Icon);
        public bool IsUnassigned => Section == null;

        [ObservableProperty] private bool _isExpanded = true;

        public ObservableCollection<LibraryAppRow> Apps { get; } = [];
        public int AppCount => Apps.Count;
        public bool HasApps => Apps.Count > 0;

        public LibrarySectionGroup(SectionModel? section, IEnumerable<LibraryAppRow> rows)
        {
            Section = section;
            foreach (var r in rows)
            {
                Apps.Add(r);
            }
        }

        [RelayCommand]
        private void ToggleExpand() => IsExpanded = !IsExpanded;
    }

    public partial class LibraryViewModel : ViewModelBase
    {
        private readonly AppRepository _appRepo = new();
        private readonly SectionRepository _sectionRepo = new();
        private readonly GenreRepository _genreRepo = new();
        private readonly PlatformRepository _platformRepo = new();
        private readonly TagRepository _tagRepo = new();
        private readonly IDialogService _dialogService = new DialogService();
        private readonly AppLaunchService _launchService = new();

        private CancellationTokenSource? _searchCts;
        private bool _suppressFilterReload = false;

        // Grouped table data
        [ObservableProperty] private ObservableCollection<LibrarySectionGroup> _sectionGroups = [];
        [ObservableProperty] private ObservableCollection<SectionModel> _allSections = [];
        [ObservableProperty] private LibraryAppRow? _selectedRow;
        [ObservableProperty] private int _totalAppsCount;

        // Shared column widths agar resize antar section tetap sinkron
        [ObservableProperty] private GridLength _colIconWidth = new(44);
        [ObservableProperty] private GridLength _colTitleWidth = new(230);
        [ObservableProperty] private GridLength _colSectionWidth = new(130);
        [ObservableProperty] private GridLength _colReleaseDateWidth = new(130);
        [ObservableProperty] private GridLength _colLastLaunchedWidth = new(145);
        [ObservableProperty] private GridLength _colUserRatingWidth = new(85);
        [ObservableProperty] private GridLength _colAppDirWidth = new(260);
        [ObservableProperty] private GridLength _colLaunchesWidth = new(105);
        [ObservableProperty] private GridLength _colStatusWidth = new(120);

        // Top Bar: Search & Sort
        [ObservableProperty] private string _searchQuery = string.Empty;
        [ObservableProperty] private ObservableCollection<UISortCriteriaModel> _sortByCriterias = new(UISortByList.UISortBy);
        [ObservableProperty] private UISortCriteriaModel? _selectedSortBy;
        [ObservableProperty] private ObservableCollection<UISortCriteriaModel> _sortDirections = new(UISortDirectionList.UISortDirection);
        [ObservableProperty] private UISortCriteriaModel? _selectedSortDirection;

        // Right Filter Sidebar
        [ObservableProperty] private bool _isFilterPanelOpen = true;
        [ObservableProperty] private bool _onlyFavorites = false;
        [ObservableProperty] private bool _onlyInstalled = false;
        [ObservableProperty] private bool _onlyPinned = false;
        [ObservableProperty] private int _selectedAppTypeIndex = 0; // 0 = All, 1 = Games, 2 = Apps

        public ObservableCollection<string> AppTypeOptions { get; } = ["All Types", "Games Only", "Apps Only"];
        [ObservableProperty] private ObservableCollection<LibraryFilterOption> _filterSections = [];
        [ObservableProperty] private ObservableCollection<LibraryFilterOption> _filterGenres = [];
        [ObservableProperty] private ObservableCollection<LibraryFilterOption> _filterPlatforms = [];
        [ObservableProperty] private ObservableCollection<LibraryFilterOption> _filterTags = [];

        public LibraryViewModel()
        {
            SelectedSortBy = SortByCriterias.FirstOrDefault();
            SelectedSortDirection = SortDirections.FirstOrDefault();

            WeakReferenceMessenger.Default.Register<SectionsUpdatedMessage>(this, async (_, _) =>
            {
                await LoadFilterMetadataAsync();
                await LoadLibraryAsync();
            });
        }

        public async Task InitializeAsync()
        {
            await LoadFilterMetadataAsync();
            await LoadLibraryAsync();
        }

        public async Task LoadFilterMetadataAsync()
        {
            var prevSec = FilterSections.Where(x => x.IsChecked).Select(x => x.Id).ToHashSet();
            var prevGen = FilterGenres.Where(x => x.IsChecked).Select(x => x.Id).ToHashSet();
            var prevPlat = FilterPlatforms.Where(x => x.IsChecked).Select(x => x.Id).ToHashSet();
            var prevTag = FilterTags.Where(x => x.IsChecked).Select(x => x.Id).ToHashSet();

            var sections = (await _sectionRepo.GetAllSectionsAsync()).ToList();
            var genres = await _genreRepo.GetAllGenresAsync();
            var platforms = await _platformRepo.GetAllPlatformsAsync();
            var tags = await _tagRepo.GetAllTagsAsync();

            AllSections = new ObservableCollection<SectionModel>(sections);

            _suppressFilterReload = true;
            FilterSections = new ObservableCollection<LibraryFilterOption>(
                sections.Select(s => new LibraryFilterOption(s.Id, s.Name, TriggerReload) { IsChecked = prevSec.Contains(s.Id) }));
            FilterGenres = new ObservableCollection<LibraryFilterOption>(
                genres.Select(g => new LibraryFilterOption(g.Id, g.Name, TriggerReload) { IsChecked = prevGen.Contains(g.Id) }));
            FilterPlatforms = new ObservableCollection<LibraryFilterOption>(
                platforms.Select(p => new LibraryFilterOption(p.Id, p.Name, TriggerReload) { IsChecked = prevPlat.Contains(p.Id) }));
            FilterTags = new ObservableCollection<LibraryFilterOption>(
                tags.Select(t => new LibraryFilterOption(t.Id, t.Name, TriggerReload) { IsChecked = prevTag.Contains(t.Id) }));
            _suppressFilterReload = false;
        }

        private void TriggerReload()
        {
            if (!_suppressFilterReload)
            {
                _ = LoadLibraryAsync();
            }
        }

        public async Task LoadLibraryAsync()
        {
            var expandedState = SectionGroups.ToDictionary(g => g.SectionId ?? Guid.Empty, g => g.IsExpanded);

            AppSortBy currentSortBy = SelectedSortBy != null ? (AppSortBy)SelectedSortBy.CriteriaId : AppSortBy.Title;
            SortDirection currentSortDir = SelectedSortDirection != null ? (SortDirection)SelectedSortDirection.CriteriaId : SortDirection.Ascending;

            var selectedSectionIds = FilterSections.Where(x => x.IsChecked).Select(x => x.Id).ToList();
            var selectedGenreIds = FilterGenres.Where(x => x.IsChecked).Select(x => x.Id).ToList();
            var selectedPlatformIds = FilterPlatforms.Where(x => x.IsChecked).Select(x => x.Id).ToList();
            var selectedTagIds = FilterTags.Where(x => x.IsChecked).Select(x => x.Id).ToList();

            bool? isGameFilter = SelectedAppTypeIndex switch
            {
                1 => true,
                2 => false,
                _ => null
            };

            var criteria = new AppFilterCriteria
            {
                SearchQuery = SearchQuery,
                OnlyFavorites = OnlyFavorites ? true : null,
                OnlyInstalled = OnlyInstalled ? true : null,
                OnlyPinned = OnlyPinned ? true : null,
                IsGame = isGameFilter,
                SectionIds = selectedSectionIds.Count > 0 ? selectedSectionIds : null,
                GenreIds = selectedGenreIds.Count > 0 ? selectedGenreIds : null,
                PlatformIds = selectedPlatformIds.Count > 0 ? selectedPlatformIds : null,
                TagIds = selectedTagIds.Count > 0 ? selectedTagIds : null,
                SortBy = currentSortBy,
                SortDirection = currentSortDir
            };

            var filteredApps = (await _appRepo.GetAppsFilteredAsync(criteria)).ToList();
            var mappings = await _sectionRepo.GetAllAppSectionMappingsAsync();

            var sectionsByApp = mappings
                .GroupBy(m => m.AppId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.SectionId).ToHashSet());

            var sectionsToShow = selectedSectionIds.Count > 0
                ? AllSections.Where(s => selectedSectionIds.Contains(s.Id)).ToList()
                : AllSections.ToList();

            var groups = new List<LibrarySectionGroup>();

            foreach (var section in sectionsToShow)
            {
                var rows = filteredApps
                    .Where(a => sectionsByApp.TryGetValue(a.Id, out var secIds) && secIds.Contains(section.Id))
                    .Select(a => new LibraryAppRow(a, section.Id, section.Name))
                    .ToList();

                // Tampilkan group jika ada app atau tidak sedang memfilter teks/section lain
                if (rows.Count > 0 || (string.IsNullOrWhiteSpace(SearchQuery) && selectedSectionIds.Count == 0))
                {
                    var grp = new LibrarySectionGroup(section, rows);
                    if (expandedState.TryGetValue(section.Id, out bool isExp))
                        grp.IsExpanded = isExp;
                    groups.Add(grp);
                }
            }

            // Unassigned apps di akhir (hanya jika tidak memfilter section spesifik)
            if (selectedSectionIds.Count == 0)
            {
                var validSectionIds = AllSections.Select(s => s.Id).ToHashSet();
                var unassignedRows = filteredApps
                    .Where(a => !sectionsByApp.TryGetValue(a.Id, out var secIds) || !secIds.Any(id => validSectionIds.Contains(id)))
                    .Select(a => new LibraryAppRow(a, null, "Unassigned"))
                    .ToList();

                var unassignedGroup = new LibrarySectionGroup(null, unassignedRows);
                if (expandedState.TryGetValue(Guid.Empty, out bool isExp))
                    unassignedGroup.IsExpanded = isExp;
                groups.Add(unassignedGroup);
            }

            SectionGroups = new ObservableCollection<LibrarySectionGroup>(groups);
            TotalAppsCount = filteredApps.Count;
        }

        private AppSortBy _activeSortBy = AppSortBy.Title;
        private SortDirection _activeSortDirection = SortDirection.Ascending;

        [RelayCommand]
        private void SortByColumn(string? columnKey)
        {
            if (string.IsNullOrWhiteSpace(columnKey)) return;

            AppSortBy targetSort = columnKey switch
            {
                "Title" => AppSortBy.Title,
                "LastLaunched" => AppSortBy.LastLaunched,
                "LaunchTimes" => AppSortBy.LaunchTimes,
                "CompletionStatus" => AppSortBy.CompletionStatus,
                "AppDir" => AppSortBy.AppDir,
                _ => AppSortBy.Title
            };

            if (_activeSortBy == targetSort)
            {
                _activeSortDirection = _activeSortDirection == SortDirection.Ascending
                    ? SortDirection.Descending
                    : SortDirection.Ascending;
            }
            else
            {
                _activeSortBy = targetSort;
                _activeSortDirection = SortDirection.Ascending;
            }

            var matchedCriteria = SortByCriterias.FirstOrDefault(c => c.CriteriaId.Equals(targetSort));
            var matchedDir = SortDirections.FirstOrDefault(d => d.CriteriaId.Equals(_activeSortDirection));

            if (matchedCriteria != null)
            {
                _suppressFilterReload = true;
                SelectedSortBy = matchedCriteria;
                if (matchedDir != null) SelectedSortDirection = matchedDir;
                _suppressFilterReload = false;
            }

            _ = LoadLibraryWithCustomSortAsync(_activeSortBy, _activeSortDirection);
        }

        private async Task LoadLibraryWithCustomSortAsync(AppSortBy sortBy, SortDirection sortDirection)
        {
            var expandedState = SectionGroups.ToDictionary(g => g.SectionId ?? Guid.Empty, g => g.IsExpanded);

            var selectedSectionIds = FilterSections.Where(x => x.IsChecked).Select(x => x.Id).ToList();
            var selectedGenreIds = FilterGenres.Where(x => x.IsChecked).Select(x => x.Id).ToList();
            var selectedPlatformIds = FilterPlatforms.Where(x => x.IsChecked).Select(x => x.Id).ToList();
            var selectedTagIds = FilterTags.Where(x => x.IsChecked).Select(x => x.Id).ToList();

            bool? isGameFilter = SelectedAppTypeIndex switch { 1 => true, 2 => false, _ => null };

            var criteria = new AppFilterCriteria
            {
                SearchQuery = SearchQuery,
                OnlyFavorites = OnlyFavorites ? true : null,
                OnlyInstalled = OnlyInstalled ? true : null,
                OnlyPinned = OnlyPinned ? true : null,
                IsGame = isGameFilter,
                SectionIds = selectedSectionIds.Count > 0 ? selectedSectionIds : null,
                GenreIds = selectedGenreIds.Count > 0 ? selectedGenreIds : null,
                PlatformIds = selectedPlatformIds.Count > 0 ? selectedPlatformIds : null,
                TagIds = selectedTagIds.Count > 0 ? selectedTagIds : null,
                SortBy = sortBy,
                SortDirection = sortDirection
            };

            var filteredApps = (await _appRepo.GetAppsFilteredAsync(criteria)).ToList();
            var mappings = await _sectionRepo.GetAllAppSectionMappingsAsync();
            var sectionsByApp = mappings.GroupBy(m => m.AppId).ToDictionary(g => g.Key, g => g.Select(x => x.SectionId).ToHashSet());

            var sectionsToShow = selectedSectionIds.Count > 0
                ? AllSections.Where(s => selectedSectionIds.Contains(s.Id)).ToList()
                : AllSections.ToList();

            var groups = new List<LibrarySectionGroup>();
            foreach (var section in sectionsToShow)
            {
                var rows = filteredApps
                    .Where(a => sectionsByApp.TryGetValue(a.Id, out var secIds) && secIds.Contains(section.Id))
                    .Select(a => new LibraryAppRow(a, section.Id, section.Name))
                    .ToList();
                if (rows.Count > 0 || (string.IsNullOrWhiteSpace(SearchQuery) && selectedSectionIds.Count == 0))
                {
                    var grp = new LibrarySectionGroup(section, rows);
                    if (expandedState.TryGetValue(section.Id, out bool isExp)) grp.IsExpanded = isExp;
                    groups.Add(grp);
                }
            }

            if (selectedSectionIds.Count == 0)
            {
                var validSectionIds = AllSections.Select(s => s.Id).ToHashSet();
                var unassignedRows = filteredApps
                    .Where(a => !sectionsByApp.TryGetValue(a.Id, out var secIds) || !secIds.Any(id => validSectionIds.Contains(id)))
                    .Select(a => new LibraryAppRow(a, null, "Unassigned"))
                    .ToList();
                var unassignedGroup = new LibrarySectionGroup(null, unassignedRows);
                if (expandedState.TryGetValue(Guid.Empty, out bool isExp)) unassignedGroup.IsExpanded = isExp;
                groups.Add(unassignedGroup);
            }

            SectionGroups = new ObservableCollection<LibrarySectionGroup>(groups);
            TotalAppsCount = filteredApps.Count;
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
                        await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(LoadLibraryAsync);
                    }
                }
                catch (OperationCanceledException) { }
            }, token);
        }

        partial void OnSelectedSortByChanged(UISortCriteriaModel? value) => TriggerReload();
        partial void OnSelectedSortDirectionChanged(UISortCriteriaModel? value) => TriggerReload();
        partial void OnOnlyFavoritesChanged(bool value) => TriggerReload();
        partial void OnOnlyInstalledChanged(bool value) => TriggerReload();
        partial void OnOnlyPinnedChanged(bool value) => TriggerReload();
        partial void OnSelectedAppTypeIndexChanged(int value) => TriggerReload();

        [RelayCommand]
        private void ToggleFilterPanel() => IsFilterPanelOpen = !IsFilterPanelOpen;

        [RelayCommand]
        private async Task ClearFiltersAsync()
        {
            _suppressFilterReload = true;
            SearchQuery = string.Empty;
            OnlyFavorites = false;
            OnlyInstalled = false;
            OnlyPinned = false;
            SelectedAppTypeIndex = 0;

            foreach (var item in FilterSections) item.IsChecked = false;
            foreach (var item in FilterGenres) item.IsChecked = false;
            foreach (var item in FilterPlatforms) item.IsChecked = false;
            foreach (var item in FilterTags) item.IsChecked = false;
            _suppressFilterReload = false;

            await LoadLibraryAsync();
        }

        [RelayCommand]
        private async Task AddAppAsync()
        {
            Guid? resultAppId = await _dialogService.ShowNewAppSelectionAsync(null);
            if (resultAppId == Guid.Empty) return;

            if (resultAppId.HasValue)
            {
                await _dialogService.ShowAppPropertiesAsync(resultAppId.Value, isNew: true, null);
            }

            await LoadLibraryAsync();
        }

        [RelayCommand]
        private async Task LaunchRowAsync(LibraryAppRow? row)
        {
            if (row == null) return;
            if (await _launchService.LaunchPrimaryActionAsync(row.App))
            {
                await LoadLibraryAsync();
            }
        }

        [RelayCommand]
        private async Task EditRowAsync(LibraryAppRow? row)
        {
            if (row == null) return;
            bool isSaved = await _dialogService.ShowAppPropertiesAsync(row.App.Id, isNew: false, row.SectionId);
            if (isSaved)
            {
                await LoadLibraryAsync();
            }
        }

        [RelayCommand]
        private static void OpenRowFolder(LibraryAppRow? row)
        {
            if (row?.App.AppDir != null)
            {
                DirectoryService.OpenDirectory(row.App.AppDir);
            }
        }

        [RelayCommand]
        private async Task PinRowAsync(LibraryAppRow? row)
        {
            if (row == null) return;
            row.App.IsPinned = !row.App.IsPinned;
            await _appRepo.UpdateAppAsync(row.App);
            await LoadLibraryAsync();
        }

        public async Task MoveRowToSectionAsync(LibraryAppRow row, Guid? targetSectionId)
        {
            if (row.SectionId == targetSectionId) return;
            await _sectionRepo.MoveAppBetweenSectionsAsync(row.App.Id, row.SectionId, targetSectionId);
            await LoadLibraryAsync();
        }

        public async Task AddRowToSectionAsync(LibraryAppRow row, Guid targetSectionId)
        {
            await _sectionRepo.AssignUnassignedAppToSectionAsync(row.App.Id, targetSectionId);
            await LoadLibraryAsync();
        }

        [RelayCommand]
        private async Task MoveSelectedRowToSectionAsync(SectionModel? targetSection)
        {
            if (SelectedRow == null || targetSection == null) return;
            await MoveRowToSectionAsync(SelectedRow, targetSection.Id);
        }

        [RelayCommand]
        private async Task AddSelectedRowToSectionAsync(SectionModel? targetSection)
        {
            if (SelectedRow == null || targetSection == null) return;
            await AddRowToSectionAsync(SelectedRow, targetSection.Id);
        }

        [RelayCommand]
        private async Task RemoveRowFromSectionAsync(LibraryAppRow? row)
        {
            if (row == null || !row.SectionId.HasValue) return;
            await _sectionRepo.RemoveAppFromSectionAsync(row.App.Id, row.SectionId.Value);
            await LoadLibraryAsync();
        }

        [RelayCommand]
        private async Task SoftDeleteRowAsync(LibraryAppRow? row)
        {
            if (row == null) return;

            bool confirmed = await _dialogService.ShowConfirmAsync(
                title: "Remove App/Game",
                message: $"Are you sure you want to remove \"{row.App.Title}\" from your library?",
                action: "Delete",
                showCancel: true,
                cancel: "Cancel"
            );

            if (!confirmed) return;

            await _appRepo.SoftDeleteAppAsync(row.App.Id);
            await LoadLibraryAsync();
        }

        [RelayCommand]
        private async Task HardDeleteRowAsync(LibraryAppRow? row)
        {
            if (row == null) return;

            bool confirmed = await _dialogService.ShowConfirmAsync(
                title: "Remove from Library",
                message: $"Are you sure you want to permanently delete \"{row.App.Title}\" from your library?",
                action: "Delete",
                showCancel: true,
                cancel: "Cancel"
            );

            if (!confirmed) return;

            await _appRepo.HardDeleteAppAsync(row.App.Id);
            await LoadLibraryAsync();
        }
    }
}

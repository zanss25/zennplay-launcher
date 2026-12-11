using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using zennplay_launcher.Models;
using zennplay_launcher.Services;
using zennplay_launcher.Services.Messages;
using zennplay_launcher.Services.Repositories;
using zennplay_launcher.Themes;
using zennplay_launcher.ViewModels.Controls;

namespace zennplay_launcher.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    // ============================================================
    // VARIABLES & VIEWMODELS
    // ============================================================

    // Menampung ViewModel dari halaman/tab yang sedang aktif
    [ObservableProperty]
    private object? _currentView;

    // Repositories & Services
    private readonly SectionRepository _sectionRepo = new();
    private readonly IDialogService _dialogService = new DialogService();

    // Child ViewModels
    private readonly SectionViewModel _sectionViewModel = new();
    private readonly LibraryViewModel _libraryViewModel = new();
    // Ganti ini ke ViewModel WorkInProgress jika sudah dibuat terpisah
    private readonly WorkInProgressViewModel _workInProgressViewModel = new();

    // Static tabs list
    [ObservableProperty]
    private ObservableCollection<SidebarTabModel> _sidebarTabs = new();

    // Active static tab
    [ObservableProperty]
    private SidebarTabModel? _selectedSidebarTab;

    // Sidebar collapsed/expanded state
    [ObservableProperty]
    private bool _isSidebarOpen = true;

    // 1. Koleksi yang di-bind ke ListBox Sidebar Sections
    [ObservableProperty]
    private ObservableCollection<SectionModel> _sections = [];

    // 2. Menampung Section yang sedang dipilih user
    [ObservableProperty]
    private SectionModel? _selectedSection;

    public MainViewModel()
    {
        // Load static tabs list
        SidebarTabs = new ObservableCollection<SidebarTabModel>(SidebarTabsList.DefaultTabs);

        // Inisialisasi load data secara aman dari konstruktor
        _ = LoadSectionsAsync();

        // LISTENER BROADCAST (Asinkron)
        WeakReferenceMessenger.Default.Register<SectionsUpdatedMessage>(this, async (_, _) =>
        {
            await LoadSectionsAsync();
        });
    }

    // ============================================================
    // THEME FUNCTIONS
    // ============================================================
    public void SetTheme()
    {
        try
        {
            ThemeManager.SetColorScheme("ObsidianPurple");
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.Message);
        }
    }

    // ============================================================
    // SECTION LOADING FUNCTIONS
    // ============================================================

    public async Task LoadSectionsAsync()
    {
        var previousSelectedId = SelectedSection?.Id;
        var dbSections = await _sectionRepo.GetAllSectionsAsync();

        Sections.Clear();
        foreach (var section in dbSections)
        {
            Sections.Add(section);
        }

        if (Sections.Any() && SelectedSidebarTab == null)
        {
            if (previousSelectedId.HasValue)
            {
                SelectedSection = Sections.FirstOrDefault(s => s.Id == previousSelectedId.Value) ?? Sections.First();
            }
            else
            {
                int startIdx = App.ActiveConfig.General.DefaultStartingSectionId;
                SelectedSection = (startIdx > 0 && startIdx <= Sections.Count)
                    ? Sections[startIdx - 1]
                    : Sections.First();
            }
        }
    }

    [RelayCommand]
    private async Task OpenSettingsAsync()
    {
        await _dialogService.ShowSettingsAsync();
    }

    [RelayCommand]
    private async Task AddSectionAsync()
    {
        await _dialogService.ShowSectionPropertiesAsync();
    }

    [RelayCommand]
    private async Task EditSectionAsync(SectionModel? section)
    {
        if (section == null) return;
        await _dialogService.ShowSectionPropertiesAsync(section);
    }

    [RelayCommand]
    private async Task DeleteSectionAsync(SectionModel? section)
    {
        if (section == null) return;

        if (Sections.Count <= 1)
        {
            await _dialogService.ShowConfirmAsync(
                title: "Cannot Delete Section",
                message: "You cannot delete the last remaining section. At least one section must exist in your library.",
                action: "Ok",
                showCancel: false
            );
            return;
        }

        bool confirmed = await _dialogService.ShowConfirmAsync(
            title: "Delete Section",
            message: $"WARNING: You are about to permanently delete the \"{section.Name}\" section!\n\n" +
                     "All apps and games inside this section will be UNASSIGNED from it (the apps themselves will NOT be deleted). " +
                     "You can still view and configure them in the Library tab, where you will be able to reassign them later (note: the Library tab is still under development).\n\n" +
                     "This action cannot be undone. Are you sure you want to proceed?",
            action: "Delete Section",
            showCancel: true,
            cancel: "Cancel"
        );

        if (!confirmed) return;

        try
        {
            await _sectionRepo.DeleteSectionAsync(section.Id, SectionRepository.SectionDeleteMode.MoveToUnassigned);
            await AppLibraryService.Instance.ReloadAsync();
            WeakReferenceMessenger.Default.Send(new SectionsUpdatedMessage());
        }
        catch (InvalidOperationException ex)
        {
            await _dialogService.ShowConfirmAsync(
                title: "Cannot Delete Section",
                message: ex.Message,
                action: "Ok",
                showCancel: false
            );
        }
    }

    // Otomatis terpicu saat SelectedSection berubah
    partial void OnSelectedSectionChanged(SectionModel? value)
    {
        if (value == null) return;

        // Reset seleksi tab statis
        SelectedSidebarTab = null;

        Debug.WriteLine("Selected Section ID: " + value.Id);
        _sectionViewModel.CurrentSection = value;
        CurrentView = _sectionViewModel;
    }

    // ============================================================
    // TABS LOADING & INTERACTION FUNCTIONS
    // ============================================================
    partial void OnSelectedSidebarTabChanged(SidebarTabModel? value)
    {
        if (value == null) return;

        // Reset seleksi pada Section list
        SelectedSection = null;

        Debug.WriteLine("Selected Static Tab ID: " + value.Id);

        // Eksekusi Logika Navigasi UI
        switch (value.Id)
        {
            case "library":
                CurrentView = _libraryViewModel;
                _ = _libraryViewModel.InitializeAsync();
                break;
            case "favorites":
            case "boards":
            case "relics":
                Debug.WriteLine("Switch case: " + value.Name);
                CurrentView = _workInProgressViewModel;
                break;
        }
    }

    [RelayCommand]
    private void ToggleSidebar()
    {
        IsSidebarOpen = !IsSidebarOpen;
    }

    public void NavigateToSection(Guid sectionId)
    {
        var target = Sections.FirstOrDefault(s => s.Id == sectionId);
        if (target != null)
        {
            SelectedSection = target;
        }
    }

    public void NavigateToStaticTab(string tabId)
    {
        var target = SidebarTabs.FirstOrDefault(t => string.Equals(t.Id, tabId, StringComparison.OrdinalIgnoreCase));
        if (target != null)
        {
            SelectedSidebarTab = target;
        }
    }
}
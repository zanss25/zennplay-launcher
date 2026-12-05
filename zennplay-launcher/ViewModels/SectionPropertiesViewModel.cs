using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Linq;
using System.Threading.Tasks;
using zennplay_launcher.Models;
using zennplay_launcher.Services;
using zennplay_launcher.Services.Messages;
using zennplay_launcher.Services.Repositories;

namespace zennplay_launcher.ViewModels
{
    public partial class SectionPropertiesViewModel : ViewModelBase
    {
        private readonly SectionRepository _sectionRepo = new();
        private readonly IDialogService _dialogService = new DialogService();
        private SectionModel? _editingSection;

        [ObservableProperty] private string _windowTitle = "ADD SECTION";
        [ObservableProperty] private string _name = string.Empty;
        [ObservableProperty] private string _desc = string.Empty;
        [ObservableProperty] private string _sortOrderText = "0";
        [ObservableProperty] private string _icon = string.Empty;
        [ObservableProperty] private bool _flagNonGameByDefault = false;
        [ObservableProperty] private bool _isExcludedByDefault = false;

        public bool IsSaved { get; private set; } = false;
        public event Action? RequestClose;

        public async Task InitializeAsync(SectionModel? section = null)
        {
            _editingSection = section;

            if (section == null)
            {
                WindowTitle = "ADD SECTION";
                Name = string.Empty;
                Desc = string.Empty;
                Icon = string.Empty;
                FlagNonGameByDefault = false;
                IsExcludedByDefault = false;

                var existingSections = await _sectionRepo.GetAllSectionsAsync();
                int nextSortOrder = existingSections.Any()
                    ? existingSections.Max(s => s.SortOrder) + 1
                    : 0;
                SortOrderText = nextSortOrder.ToString();
            }
            else
            {
                WindowTitle = "EDIT SECTION";
                Name = section.Name ?? string.Empty;
                Desc = section.Desc ?? string.Empty;
                SortOrderText = section.SortOrder.ToString();
                Icon = section.Icon ?? string.Empty;
                FlagNonGameByDefault = !section.IsGameByDefault;
                IsExcludedByDefault = section.IsExcludedByDefault;
            }
        }

        [RelayCommand]
        private async Task PickIconAsync()
        {
            string? picked = await _dialogService.ShowIconPickerAsync(Icon);
            if (!string.IsNullOrWhiteSpace(picked))
            {
                Icon = picked;
            }
        }

        [RelayCommand]
        private async Task SaveAsync()
        {
            if (string.IsNullOrWhiteSpace(Name))
                return;

            int sortOrder = int.TryParse(SortOrderText, out int parsed) ? parsed : 0;

            if (_editingSection == null)
            {
                var newSection = new SectionModel
                {
                    Name = Name.Trim(),
                    Desc = string.IsNullOrWhiteSpace(Desc) ? null : Desc.Trim(),
                    SortOrder = sortOrder,
                    Icon = string.IsNullOrWhiteSpace(Icon) ? null : Icon.Trim(),
                    IsGameByDefault = !FlagNonGameByDefault,
                    IsExcludedByDefault = IsExcludedByDefault
                };

                await _sectionRepo.AddSectionAsync(newSection);
            }
            else
            {
                _editingSection.Name = Name.Trim();
                _editingSection.Desc = string.IsNullOrWhiteSpace(Desc) ? null : Desc.Trim();
                _editingSection.SortOrder = sortOrder;
                _editingSection.Icon = string.IsNullOrWhiteSpace(Icon) ? null : Icon.Trim();
                _editingSection.IsGameByDefault = !FlagNonGameByDefault;
                _editingSection.IsExcludedByDefault = IsExcludedByDefault;

                await _sectionRepo.UpdateSectionAsync(_editingSection);
            }

            IsSaved = true;
            WeakReferenceMessenger.Default.Send(new SectionsUpdatedMessage());
            RequestClose?.Invoke();
        }

        [RelayCommand]
        private void Cancel()
        {
            IsSaved = false;
            RequestClose?.Invoke();
        }
    }
}

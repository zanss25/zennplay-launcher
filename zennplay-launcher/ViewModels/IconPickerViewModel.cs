using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using zennplay_launcher.Models;

namespace zennplay_launcher.ViewModels
{
    public partial class IconPickerViewModel : ViewModelBase
    {
        [ObservableProperty] private string _searchQuery = string.Empty;
        [ObservableProperty] private AppIconDefinition? _selectedIcon;
        [ObservableProperty] private ObservableCollection<AppIconDefinition> _filteredIcons = [];

        public string? ResultIconKey { get; private set; }
        public event Action<string?>? RequestClose;

        public IconPickerViewModel(string? currentIconKey = null)
        {
            RefreshFilter();
            if (!string.IsNullOrWhiteSpace(currentIconKey))
            {
                SelectedIcon = FilteredIcons.FirstOrDefault(i =>
                    i.Key.Equals(currentIconKey, StringComparison.OrdinalIgnoreCase));
            }
        }

        partial void OnSearchQueryChanged(string value)
        {
            RefreshFilter();
        }

        private void RefreshFilter()
        {
            var items = string.IsNullOrWhiteSpace(SearchQuery)
                ? AppIconRegistry.All
                : AppIconRegistry.All.Where(i =>
                    i.DisplayName.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase) ||
                    i.Key.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase));

            FilteredIcons = new ObservableCollection<AppIconDefinition>(items);
        }

        [RelayCommand]
        private void SelectIcon(AppIconDefinition? icon)
        {
            if (icon == null) return;
            SelectedIcon = icon;
        }

        [RelayCommand]
        private void Confirm()
        {
            ResultIconKey = SelectedIcon?.Key;
            RequestClose?.Invoke(ResultIconKey);
        }

        [RelayCommand]
        private void Cancel()
        {
            ResultIconKey = null;
            RequestClose?.Invoke(null);
        }
    }
}

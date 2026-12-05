using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using System;
using System.Threading.Tasks;
using zennplay_launcher.Models;
using zennplay_launcher.ViewModels;
using zennplay_launcher.Views;

namespace zennplay_launcher.Services
{
    public class DialogService : IDialogService
    {
        private readonly Window? _mainWindow;

        // 1. Constructor jika ingin passing Window spesifik
        public DialogService(Window mainWindow) => _mainWindow = mainWindow;

        // 2. Constructor default (mengambil MainWindow otomatis dari App Lifecycle)
        public DialogService()
        {
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                _mainWindow = desktop.MainWindow;
            }
        }

        private Window? GetActiveWindow()
        {
            if (_mainWindow != null) return _mainWindow;

            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                return desktop.MainWindow;
            }

            return null;
        }

        public async Task<Guid?> ShowNewAppSelectionAsync(Guid? targetSectionId = null)
        {
            var parent = GetActiveWindow();
            if (parent == null) return null;

            var win = new NewAppSelectionWindow();
            var vm = new NewAppSelectionViewModel
            {
                StorageProvider = win.StorageProvider,
                TargetSectionId = targetSectionId 
            };

            win.DataContext = vm;
            vm.RequestClose += (newAppId) => win.Close(newAppId);

            return await win.ShowDialog<Guid?>(parent);
        }

        public async Task<bool> ShowAppPropertiesAsync(Guid appId, bool isNew, Guid? sectionId)
        {
            var parent = GetActiveWindow();
            if (parent == null) return false;

            var win = new AppPropertiesWindow(appId, isNew, sectionId);
            await win.ShowDialog(parent);
            return win.IsSaved;
        }

        public async Task<bool> ShowSectionPropertiesAsync(SectionModel? section = null)
        {
            var parent = GetActiveWindow();
            if (parent == null) return false;

            var win = new SectionPropertiesWindow();
            var vm = new SectionPropertiesViewModel();
            await vm.InitializeAsync(section);

            vm.RequestClose += () => win.Close(vm.IsSaved);
            win.DataContext = vm;

            return await win.ShowDialog<bool>(parent);
        }

        public async Task<string?> ShowIconPickerAsync(string? currentIconKey = null)
        {
            var parent = GetActiveWindow();
            if (parent == null) return null;

            var win = new IconPickerWindow();
            var vm = new IconPickerViewModel(currentIconKey);

            vm.RequestClose += (selectedKey) => win.Close(selectedKey);
            win.DataContext = vm;

            return await win.ShowDialog<string?>(parent);
        }

        public async Task ShowSettingsAsync()
        {
            var parent = GetActiveWindow();
            if (parent == null) return;

            var win = new SettingsWindow();
            var vm = new SettingsViewModel
            {
                StorageProvider = win.StorageProvider
            };

            win.DataContext = vm;
            await win.ShowDialog(parent);
        }

        public async Task<bool> ShowAppActionPropertiesAsync(AppActionModel action)
        {
            var parent = GetActiveWindow();
            if (parent == null) return false;

            var win = new AppActionPropertiesWindow();
            var vm = new AppActionPropertiesViewModel();

            vm.StorageProvider = win.StorageProvider;
            vm.LoadFromModel(action);
            vm.RequestClose += () => win.Close(vm.IsSaved);
            win.DataContext = vm;

            return await win.ShowDialog<bool>(parent);
        }

        public async Task<bool> ShowAppLinkPropertiesAsync(AppLinkModel link)
        {
            var parent = GetActiveWindow();
            if (parent == null) return false;

            var win = new AppLinkPropertiesWindow();
            var vm = new AppLinkPropertiesViewModel();

            vm.LoadFromModel(link);
            vm.RequestClose += () => win.Close(vm.IsSaved);
            win.DataContext = vm;

            return await win.ShowDialog<bool>(parent);
        }

        public async Task<bool> ShowConfirmAsync(string title, string message, 
                                                 string action = "Ok", bool showCancel = true, 
                                                 string cancel = "Cancel")
        {
            var parent = GetActiveWindow();
            if (parent == null) return false;

            var popup = new PopupView(title, message, action, showCancel, cancel);
            return await popup.ShowDialog<bool>(parent);
        }

        public async Task<string> ShowInputAsync(string title, string message, 
                                                 string text, string action = "Ok", string cancel = "Cancel")
        {
            var parent = GetActiveWindow();
            if (parent == null) return string.Empty;

            var input = new InputPopupView(title, message, text, action, cancel);
            return await input.ShowDialog<string>(parent);
        }

    }
}
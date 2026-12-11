using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using zennplay_launcher.Models;
using zennplay_launcher.Services;
using zennplay_launcher.Services.Platforms;
using zennplay_launcher.Services.Repositories;
using zennplay_launcher.ViewModels;
using zennplay_launcher.Views;


namespace zennplay_launcher;

public partial class App : Application
{
    public static IAppPlatformService PlatformService { get; private set; } = null!;
    public static UserConfigModel ActiveConfig { get; private set; } = null!;
    public static TrayIconService? TrayService { get; private set; }
    public static bool IsExiting { get; private set; }

    public static void RequestExit()
    {
        IsExiting = true;
        if (Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown();
        }
    }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        IdentifyOSPlatform();
        ActiveConfig = ConfigServices.LoadConfig();
    }

    private static void IdentifyOSPlatform()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            PlatformService = new WindowsAppService();
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            PlatformService = new LinuxAppService();
        }
        else
        {
            throw new PlatformNotSupportedException("OS tidak didukung.");
        }
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var dbInitializer = new DatabaseInitializer();
        dbInitializer.Initialize();
        _ = AppLibraryService.Instance.ReloadAsync();

        ConfigServices.CreateDefaultConfig();

        if (!string.IsNullOrWhiteSpace(ActiveConfig.Appearance.ActiveTheme))
        {
            Themes.ThemeManager.SetColorScheme(ActiveConfig.Appearance.ActiveTheme);
        }

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            var mainViewModel = new MainViewModel();
            desktop.MainWindow = new MainWindow
            {
                DataContext = mainViewModel,
            };

            TrayService = new TrayIconService(desktop, mainViewModel);
            desktop.Exit += (_, _) =>
            {
                IsExiting = true;
                TrayService?.Dispose();
                TrayService = null;
            };

            Program.InstanceGuard!.ActivationRequested += () =>
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    var w = desktop.MainWindow;
                    if (w is MainWindow mainWindow)
                    {
                        mainWindow.RestoreAndFocus();
                        return;
                    }
                    if (w == null) return;
                    if (w.WindowState == WindowState.Minimized)
                        w.WindowState = WindowState.Normal;
                    w.Show();
                    w.Activate();
                });

            Program.InstanceGuard.StartListening();
        }

        base.OnFrameworkInitializationCompleted();
    }
}

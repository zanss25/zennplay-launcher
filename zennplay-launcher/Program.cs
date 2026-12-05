using Avalonia;
using System;
using zennplay_launcher.Services;

namespace zennplay_launcher;

sealed class Program
{
    private const string ThisAppId = "ZennPlay";

    public static SingleInstanceGuard? InstanceGuard { get; private set; }

    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        InstanceGuard = SingleInstanceGuard.TryAcquire(ThisAppId);
        if (InstanceGuard == null)
        {
            SingleInstanceGuard.SignalExisting(ThisAppId);
            return; // keluar, instance lain sudah berjalan
        }

        using (InstanceGuard)
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}

using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using zennplay_launcher.Models;
using zennplay_launcher.Services.Messages;
using zennplay_launcher.Services.Repositories;

namespace zennplay_launcher.Services
{
    public class AppLaunchService
    {
        private readonly LaunchSessionRepository _launchSessionRepo = new();
        private readonly AppProcessMonitor _monitor = new();

        // satu monitor per app; juga dipakai untuk menjawab "apakah app ini sedang jalan?"
        private static readonly ConcurrentDictionary<Guid, CancellationTokenSource> _running = new();

        public static bool IsRunning(Guid appId) => _running.ContainsKey(appId);

        public async Task<bool> LaunchPrimaryActionAsync(AppModel app, bool bypassPostLaunch = false)
        {
            var actions = await AppLibraryService.Instance.GetAppActionsAsync(app.Id);
            var primaryAction = actions.FirstOrDefault();

            if (primaryAction == null || string.IsNullOrWhiteSpace(primaryAction.Target))
            {
                Debug.WriteLine($"No launchable action found for '{app.Title}'.");
                return false;
            }

            return await LaunchActionAsync(primaryAction, app, bypassPostLaunch);
        }

        public async Task<bool> LaunchActionAsync(AppActionModel action, AppModel? app, bool bypassPostLaunch = false)
        {
            if (app == null) return false;

            if (string.IsNullOrWhiteSpace(action.Target))
                return false;

            if (app != null && IsRunning(app.Id))
                return false; // cegah launch ganda

            try
            {
                string workingDir = Path.GetDirectoryName(action.Target) ?? string.Empty;
                if (string.IsNullOrWhiteSpace(workingDir) && app != null && !string.IsNullOrWhiteSpace(app.AppDir))
                {
                    workingDir = app.AppDir;
                }

                string arguments = action.LaunchOptions ?? string.Empty;

                Debug.WriteLine($"Launching action '{action.DisplayName}' -> Target: '{action.Target}', Args: '{arguments}'");
                int? pid = await App.PlatformService.LaunchAppAsync(
                    action.Target, workingDir, arguments, app?.Id ?? Guid.Empty);

                // pid dikirim ke sini: memulai pelacakan di latar belakang
                if (app != null && pid is int rootPid)
                {
                    _ = TrackAsync(app.Id, rootPid);
                }
                else if (app != null)
                {
                    // tidak ada PID untuk dilacak (misalnya target .url): catat sebagai sesi instan seperti sebelumnya
                    Guid sessionId = await _launchSessionRepo.StartSessionAsync(app.Id);
                    await _launchSessionRepo.EndSessionAsync(sessionId, app.Id);
                    await AppLibraryService.Instance.RefreshAppStatsAsync(app.Id);
                    WeakReferenceMessenger.Default.Send(new AppExitedMessage(app.Id, TimeSpan.Zero));
                }

                if (!bypassPostLaunch && app != null)
                {
                    var postLaunchAction = app.IsGame
                        ? App.ActiveConfig.General.GamePostLaunchAction
                        : App.ActiveConfig.General.AppPostLaunchAction;

                    WeakReferenceMessenger.Default.Send(new PostLaunchActionMessage(postLaunchAction));
                }

                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to launch action '{action.DisplayName}': {ex.Message}");
                return false;
            }
        }

        private async Task TrackAsync(Guid appId, int rootPid)
        {
            var cts = new CancellationTokenSource();
            if (!_running.TryAdd(appId, cts)) return;

            Guid sessionId = await _launchSessionRepo.StartSessionAsync(appId);
            await AppLibraryService.Instance.RefreshAppStatsAsync(appId);
            try
            {
                await _monitor.MonitorAsync(appId, rootPid, cts.Token);
            }
            finally
            {
                _running.TryRemove(appId, out _);
                await _launchSessionRepo.EndSessionAsync(sessionId, appId);
                await AppLibraryService.Instance.RefreshAppStatsAsync(appId);
            }
        }

        public static void StopTracking(Guid appId)
        {
            if (_running.TryGetValue(appId, out var cts)) cts.Cancel();
        }
    }
}
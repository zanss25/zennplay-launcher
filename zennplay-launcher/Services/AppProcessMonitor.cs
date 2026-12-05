using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using zennplay_launcher;
using zennplay_launcher.Services.Messages;

public sealed class AppProcessMonitor
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan HandoffGrace = TimeSpan.FromSeconds(10);

    public async Task MonitorAsync(Guid appId, int rootPid, CancellationToken ct)
    {
        var started = DateTime.UtcNow;
        var tracker = App.PlatformService.CreateTracker(appId, rootPid);
        var current = new HashSet<int>(tracker.Poll());

        if (current.Count == 0)
        {
            WeakReferenceMessenger.Default.Send(new AppExitedMessage(appId, TimeSpan.Zero));
            return;
        }
        WeakReferenceMessenger.Default.Send(new AppStartedMessage(appId, rootPid));

        DateTime? emptySince = null;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(PollInterval, ct);
                var now = tracker.Poll();

                foreach (var pid in now.Except(current))
                    WeakReferenceMessenger.Default.Send(new AppProcessChangedMessage(appId, pid, true));
                foreach (var pid in current.Except(now))
                    WeakReferenceMessenger.Default.Send(new AppProcessChangedMessage(appId, pid, false));

                current = new HashSet<int>(now);

                if (current.Count > 0) { emptySince = null; continue; }
                emptySince ??= DateTime.UtcNow;
                if (DateTime.UtcNow - emptySince > HandoffGrace) break;
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            WeakReferenceMessenger.Default.Send(new AppExitedMessage(appId, DateTime.UtcNow - started));
        }
    }
}
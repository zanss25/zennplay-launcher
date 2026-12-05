using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.Versioning;
using System.Text;
using System.Threading.Tasks;

namespace zennplay_launcher.Services.Platforms
{
    [SupportedOSPlatform("windows")]
    internal sealed class WindowsProcessTracker : IAppProcessTracker
    {
        private readonly Dictionary<int, DateTime> _tracked = new(); // pid -> StartTime

        public WindowsProcessTracker(int rootPid) => TryTrack(rootPid, null);

        public IReadOnlySet<int> Poll()
        {
            var parentMap = WindowsProcessSnapshot.GetParentMap();

            // 1) cari anak baru dulu, sebelum membuang yang mati
            bool added;
            do
            {
                added = false;
                foreach (var (pid, ppid) in parentMap)
                {
                    if (_tracked.ContainsKey(pid) || !_tracked.TryGetValue(ppid, out var parentStart)) continue;
                    if (TryTrack(pid, parentStart)) added = true;
                }
            } while (added);

            // 2) buang yang sudah mati
            foreach (var (pid, start) in _tracked.ToList())
                if (!IsAlive(pid, start)) _tracked.Remove(pid);

            return _tracked.Keys.ToHashSet();
        }

        private bool TryTrack(int pid, DateTime? notBefore)
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                var start = p.StartTime;
                if (notBefore is { } min && start < min) return false;
                _tracked[pid] = start;
                return true;
            }
            catch { return false; }
        }

        private static bool IsAlive(int pid, DateTime expectedStart)
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                return !p.HasExited && Math.Abs((p.StartTime - expectedStart).TotalSeconds) < 1;
            }
            catch { return false; }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace zennplay_launcher.Services.Platforms
{
    internal sealed class LinuxProcessTracker : IAppProcessTracker
    {
        private readonly byte[] _marker;
        private readonly int _rootPid;

        public LinuxProcessTracker(Guid appId, int rootPid)
        {
            _rootPid = rootPid;
            _marker = Encoding.UTF8.GetBytes($"ZENN_APP_ID={appId}");
        }

        public IReadOnlySet<int> Poll()
        {
            var result = new HashSet<int>();
            foreach (var dir in Directory.EnumerateDirectories("/proc"))
            {
                if (!int.TryParse(Path.GetFileName(dir), out int pid)) continue;
                try
                {
                    var env = File.ReadAllBytes(Path.Combine(dir, "environ"));
                    if (ContainsEntry(env)) result.Add(pid);
                }
                catch { } // proses sudah hilang, atau bukan milik user ini
            }
            return result;
        }

        private bool ContainsEntry(byte[] env)
        {
            // entri environ dipisah byte 0; cocokkan satu entri utuh
            int start = 0;
            for (int i = 0; i <= env.Length; i++)
            {
                if (i == env.Length || env[i] == 0)
                {
                    if (i - start == _marker.Length && env.AsSpan(start, i - start).SequenceEqual(_marker))
                        return true;
                    start = i + 1;
                }
            }
            return false;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace zennplay_launcher.Services.Platforms
{
    public interface IAppProcessTracker
    {
        // PID semua proses yang saat ini termasuk aplikasi ini
        IReadOnlySet<int> Poll();
    }
}

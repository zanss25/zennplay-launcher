using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace zennplay_launcher.Services.Messages
{
    public record AppStartedMessage(Guid AppId, int RootPid);
    public record AppProcessChangedMessage(Guid AppId, int Pid, bool Added);
    public record AppExitedMessage(Guid AppId, TimeSpan Duration);
}

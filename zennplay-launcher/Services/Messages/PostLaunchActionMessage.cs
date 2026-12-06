using zennplay_launcher.Models;

namespace zennplay_launcher.Services.Messages
{
    public sealed record PostLaunchActionMessage
    {
        public PostLaunchActions PostLaunchAction { get; }

        public PostLaunchActionMessage(PostLaunchActions postLaunchAction)
        {
            PostLaunchAction = postLaunchAction;
        }
    }
}

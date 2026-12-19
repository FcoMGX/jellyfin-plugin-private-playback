using Jellyfin.Plugin.PrivatePlayback.Policies;

namespace Jellyfin.Plugin.PrivatePlayback.Services;

internal interface IPrivacyIndex
{
    Guid[] FindItems(Guid userId, PlaybackPolicy policy);
}

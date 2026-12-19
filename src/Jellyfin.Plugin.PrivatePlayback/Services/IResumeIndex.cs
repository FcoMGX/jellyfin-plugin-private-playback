namespace Jellyfin.Plugin.PrivatePlayback.Services;

internal interface IResumeIndex
{
    Guid[] FindItems(Guid userId);
}

using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;

namespace Jellyfin.Plugin.PrivatePlayback.Services;

internal sealed class PlaybackDataMaintenance : IPlaybackDataMaintenance
{
    private readonly ILibraryManager _libraryManager;
    private readonly PolicyUserDataManager _userDataManager;
    private readonly IUserManager _userManager;

    public PlaybackDataMaintenance(
        ILibraryManager libraryManager,
        IUserManager userManager,
        PolicyUserDataManager decoratedManager)
    {
        _libraryManager = libraryManager;
        _userManager = userManager;
        _userDataManager = decoratedManager;
    }

    public PlaybackDataPreview Preview(Guid userId, CancellationToken cancellationToken)
    {
        var user = GetUser(userId);
        var count = 0;
        foreach (var item in GetItems())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_userDataManager.HasPersistedPlaybackData(user, item, cancellationToken))
            {
                count++;
            }
        }

        return new PlaybackDataPreview(userId, count);
    }

    public PlaybackDataCleanupResult Clear(Guid userId, CancellationToken cancellationToken)
    {
        var user = GetUser(userId);
        var count = 0;
        foreach (var item in GetItems())
        {
            cancellationToken.ThrowIfCancellationRequested();
            // The library query can return detached instances. Jellyfin 12.4 refreshes
            // only the instance passed to SaveUserData, so write through its item cache.
            if (_userDataManager.HasPersistedPlaybackData(user, item, cancellationToken)
                && _libraryManager.GetItemById(item.Id) is { } current
                && _userDataManager.ClearPersistedPlaybackData(user, current, cancellationToken))
            {
                count++;
            }
        }

        return new PlaybackDataCleanupResult(userId, count);
    }

    private IReadOnlyList<BaseItem> GetItems()
        => _libraryManager.GetItemList(new InternalItemsQuery
        {
            Recursive = true,
            IsFolder = false,
            IncludeAlternateVersions = true,
            EnableTotalRecordCount = false,
            MediaTypes = [MediaType.Audio, MediaType.Video, MediaType.Book]
        });

    private Jellyfin.Database.Implementations.Entities.User GetUser(Guid userId)
        => _userManager.GetUserById(userId)
            ?? throw new KeyNotFoundException("The requested Jellyfin user does not exist.");
}

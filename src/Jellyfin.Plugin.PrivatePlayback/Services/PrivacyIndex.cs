using Jellyfin.Database.Implementations;
using Jellyfin.Plugin.PrivatePlayback.Policies;
using Microsoft.EntityFrameworkCore;

namespace Jellyfin.Plugin.PrivatePlayback.Services;

internal sealed class PrivacyIndex(IDbContextFactory<JellyfinDbContext> factory) : IPrivacyIndex
{
    public Guid[] FindItems(Guid userId, PlaybackPolicy policy)
    {
        // Jellyfin keeps detached keys on a placeholder when media is removed.
        // They have no live library item and can be reattached on the next scan.
        using var context = factory.CreateDbContext();
        var rows = context.UserData.Where(row => row.UserId == userId
            && ((!policy.RememberProgress && row.PlaybackPositionTicks != 0)
                || (!policy.RememberWatched && row.Played)
                || (!policy.RecordHistory && (row.PlayCount != 0 || row.LastPlayedDate != null))
                || (policy.IsIncognito && (row.IsFavorite || row.Rating != null || row.Likes != null
                    || row.AudioStreamIndex != null || row.SubtitleStreamIndex != null))));
        rows.Where(row => row.RetentionDate != null)
            .ExecuteUpdate(update => update
                .SetProperty(row => row.PlaybackPositionTicks, row => policy.RememberProgress ? row.PlaybackPositionTicks : 0)
                .SetProperty(row => row.Played, row => policy.RememberWatched && row.Played)
                .SetProperty(row => row.PlayCount, row => policy.RecordHistory ? row.PlayCount : 0)
                .SetProperty(row => row.LastPlayedDate, row => policy.RecordHistory ? row.LastPlayedDate : null)
                .SetProperty(row => row.IsFavorite, row => !policy.IsIncognito && row.IsFavorite)
                .SetProperty(row => row.Rating, row => policy.IsIncognito ? null : row.Rating)
                .SetProperty(row => row.Likes, row => policy.IsIncognito ? null : row.Likes)
                .SetProperty(row => row.AudioStreamIndex, row => policy.IsIncognito ? null : row.AudioStreamIndex)
                .SetProperty(row => row.SubtitleStreamIndex, row => policy.IsIncognito ? null : row.SubtitleStreamIndex));

        // Keep the live item and Jellyfin's user-data cache coherent via IUserDataManager.
        return rows.Where(row => row.RetentionDate == null)
            .Select(row => row.ItemId)
            .Distinct()
            .ToArray();
    }
}

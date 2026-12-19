using Jellyfin.Database.Implementations;
using Microsoft.EntityFrameworkCore;

namespace Jellyfin.Plugin.PrivatePlayback.Services;

internal sealed class ResumeIndex(IDbContextFactory<JellyfinDbContext> factory) : IResumeIndex
{
    public Guid[] FindItems(Guid userId)
    {
        // The Resume API coalesces alternate versions. Query IDs only so that every
        // edition is included, then perform all writes through Jellyfin's cache.
        using var context = factory.CreateDbContext();
        return context.UserData
            .Where(row => row.UserId == userId && row.PlaybackPositionTicks != 0 && row.RetentionDate == null)
            .Select(row => row.ItemId)
            .Distinct()
            .ToArray();
    }
}

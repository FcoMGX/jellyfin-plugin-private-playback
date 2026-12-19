using Jellyfin.Database.Implementations;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Interfaces;
using Jellyfin.Database.Implementations.Locking;
using Jellyfin.Plugin.PrivatePlayback.Policies;
using Jellyfin.Plugin.PrivatePlayback.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Jellyfin.Plugin.PrivatePlayback.Tests;

public sealed class PrivacyIndexTests
{
    [Theory]
    [InlineData(true, false, false, false)]
    [InlineData(false, false, false, false)]
    [InlineData(false, true, true, false)]
    [InlineData(false, false, true, true)]
    [InlineData(false, true, false, true)]
    public void RetainedKeysAreClearedSelectivelyAndLiveItemsAreReturnedOnce(
        bool incognito, bool resume, bool watched, bool history)
    {
        // Only user data is seeded. The shared placeholder represents two deleted items.
        using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=False");
        connection.Open();
        var factory = new DatabaseFactory(connection);
        using var db = factory.CreateDbContext();
        db.Database.EnsureCreated();
        var user = Guid.NewGuid();
        var other = Guid.NewGuid();
        var live = Guid.NewGuid();
        var placeholder = Guid.NewGuid();
        var removed = DateTime.UtcNow;
        db.UserData.AddRange(
            Seed(user, live, "a", null),
            Seed(user, live, "b", null),
            Seed(user, placeholder, "a", removed),
            Seed(user, placeholder, "b", removed),
            Seed(other, placeholder, "a", removed),
            Seed(other, Guid.NewGuid(), "b", null));
        db.SaveChanges();
        db.ChangeTracker.Clear();
        var index = new PrivacyIndex(factory);
        var policy = incognito ? PlaybackPolicy.Incognito : new PlaybackPolicy(resume, watched, history);
        Assert.Equal(live, Assert.Single(index.FindItems(user, policy)));
        Assert.Equal(live, Assert.Single(index.FindItems(user, policy)));

        var rows = db.UserData.AsNoTracking().ToList();
        Assert.Equal(6, rows.Count);
        foreach (var row in rows.Where(row => row.UserId == user && row.RetentionDate.HasValue))
        {
            Assert.Equal(removed, row.RetentionDate);
            Assert.Equal(resume ? 50L : 0L, row.PlaybackPositionTicks);
            Assert.Equal(watched, row.Played);
            Assert.Equal(history ? 2 : 0, row.PlayCount);
            Assert.Equal(history, row.LastPlayedDate.HasValue);
            Assert.Equal(!incognito, row.IsFavorite);
            Assert.Equal(incognito ? null : 8d, row.Rating);
            Assert.Equal(incognito ? null : true, row.Likes);
            Assert.Equal(incognito ? null : 1, row.AudioStreamIndex);
            Assert.Equal(incognito ? null : 2, row.SubtitleStreamIndex);
        }

        Assert.All(rows.Where(row => row.UserId == other || row.ItemId == live), row =>
        {
            Assert.True(row.IsFavorite);
            Assert.True(row.Played);
            Assert.Equal(8d, row.Rating);
            Assert.Equal(50L, row.PlaybackPositionTicks);
            Assert.Equal(2, row.PlayCount);
        });
    }

    private static UserData Seed(Guid user, Guid item, string key, DateTime? removed)
        => new()
        {
            ItemId = item,
            Item = null,
            UserId = user,
            User = null,
            CustomDataKey = key,
            RetentionDate = removed,
            Rating = 8,
            Likes = true,
            IsFavorite = true,
            Played = true,
            LastPlayedDate = DateTime.UtcNow,
            PlayCount = 2,
            PlaybackPositionTicks = 50,
            AudioStreamIndex = 1,
            SubtitleStreamIndex = 2
        };

    private sealed class DatabaseFactory(SqliteConnection connection) : IDbContextFactory<JellyfinDbContext>
    {
        public JellyfinDbContext CreateDbContext() => new(
            new DbContextOptionsBuilder<JellyfinDbContext>().UseSqlite(connection).Options,
            NullLogger<JellyfinDbContext>.Instance,
            Substitute.For<IJellyfinDatabaseProvider>(),
            new NoLockBehavior(NullLogger<NoLockBehavior>.Instance));
    }
}

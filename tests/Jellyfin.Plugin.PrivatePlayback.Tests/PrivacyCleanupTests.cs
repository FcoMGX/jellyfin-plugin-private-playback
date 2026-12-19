using Jellyfin.Plugin.PrivatePlayback.Policies;
using Jellyfin.Plugin.PrivatePlayback.Services;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Jellyfin.Plugin.PrivatePlayback.Tests;

public sealed class PrivacyCleanupTests
{
    private readonly PolicyRegistry _policies = new();
    private readonly FakeUserDataManager _inner = new();
    private readonly IUserManager _users = Substitute.For<IUserManager>();
    private readonly ILibraryManager _library = Substitute.For<ILibraryManager>();
    private readonly StubIndex _index = new();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StartupAndSaveWipeOnlyBlockedResumePositionsAcrossEditions(bool startup)
    {
        var user = TestObjects.User("protected", 1);
        var normal = TestObjects.User("normal", 2);
        var first = TestObjects.Video();
        var second = TestObjects.Video();
        var policy = new Dictionary<Guid, PlaybackPolicy>
        {
            [user.Id] = new PlaybackPolicy(false, true, true),
            [normal.Id] = PlaybackPolicy.Normal,
            [Guid.NewGuid()] = PlaybackPolicy.FullPrivate
        };
        _index.Query = _ => [first.Id, second.Id];
        _users.GetUserById(user.Id).Returns(user);
        _users.GetUserById(normal.Id).Returns(normal);
        var seed = TestObjects.Data(300, true, 5, DateTime.UtcNow);
        seed.IsFavorite = true;
        seed.Rating = 8;
        seed.AudioStreamIndex = 5;
        seed.SubtitleStreamIndex = 2;
        foreach (var item in new[] { first, second })
        {
            _library.GetItemById(item.Id).Returns(item);
            _inner.Seed(user, item, seed);
            _inner.Seed(normal, item, seed);
        }

        if (startup)
        {
            _policies.Publish(policy);
        }

        var cleanup = CreateCleanup();
        await cleanup.StartAsync(CancellationToken.None);
        Assert.Equal(startup ? 2 : 0, _inner.SaveCount);
        _policies.Publish(policy);
        _policies.Publish(policy);
        Assert.Equal(2, _inner.SaveCount);
        Assert.DoesNotContain(normal.Id, _index.Requested);
        var expected = PolicyUserDataManager.Clone(seed);
        expected.PlaybackPositionTicks = 0;
        foreach (var item in new[] { first, second })
        {
            Assert.True(PolicyUserDataManager.PersistedValuesEqual(expected, _inner.Persisted(user, item)));
            Assert.True(PolicyUserDataManager.PersistedValuesEqual(seed, _inner.Persisted(normal, item)));
        }

        await cleanup.StopAsync(CancellationToken.None);
        _inner.Seed(user, first, seed);
        _policies.Publish(policy);
        Assert.Equal(2, _inner.SaveCount);
    }

    [Fact]
    public async Task FailureIsReportedAndTheNextSaveRetries()
    {
        var user = TestObjects.User("protected", 1);
        _users.GetUserById(user.Id).Returns(user);
        var rules = new Dictionary<Guid, PlaybackPolicy> { [user.Id] = PlaybackPolicy.Incognito };
        _policies.Publish(rules);
        _index.Query = _ => _index.Requested.Count switch
        {
            1 => throw new IOException(),
            2 => [Guid.NewGuid()],
            _ => []
        };
        var cleanup = CreateCleanup();
        await cleanup.StartAsync(CancellationToken.None);
        Assert.True(_policies.CleanupPending);
        _policies.Publish(rules);
        Assert.True(_policies.CleanupPending);
        _policies.Publish(rules);
        Assert.False(_policies.CleanupPending);
        await cleanup.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task UnavailableItemDoesNotPreventCleanupOfOtherEditions()
    {
        var user = TestObjects.User("protected", 1);
        var item = TestObjects.Video();
        var missing = Guid.NewGuid();
        _policies.Publish(new Dictionary<Guid, PlaybackPolicy> { [user.Id] = PlaybackPolicy.FullPrivate });
        _users.GetUserById(user.Id).Returns(user);
        _index.Query = _ => [missing, item.Id];
        _library.GetItemById(missing).Returns(_ => throw new IOException());
        _library.GetItemById(item.Id).Returns(item);
        _inner.Seed(user, item, TestObjects.Data(300));
        await CreateCleanup().StartAsync(CancellationToken.None);
        Assert.True(_policies.CleanupPending);
        Assert.Equal(0, _inner.Persisted(user, item).PlaybackPositionTicks);
    }

    [Fact]
    public async Task ReplacedManagerCannotRunDestructiveCleanup()
    {
        _policies.Publish(new Dictionary<Guid, PlaybackPolicy> { [Guid.NewGuid()] = PlaybackPolicy.Incognito });
        await CreateCleanup(_inner).StartAsync(CancellationToken.None);
        Assert.Empty(_users.ReceivedCalls());
    }

    [Theory]
    [InlineData(true, false, false, false)]
    [InlineData(false, false, true, true)]
    [InlineData(false, true, true, false)]
    [InlineData(false, true, false, true)]
    public async Task ActivationErasesOnlyTheProtectedFields(bool incognito, bool progress, bool watched, bool history)
    {
        var user = TestObjects.User("protected", 1);
        var item = TestObjects.Video();
        _users.GetUserById(user.Id).Returns(user);
        _library.GetItemById(item.Id).Returns(item);
        _index.Query = _ => [item.Id];
        var seed = TestObjects.Data(300, true, 5, DateTime.UtcNow);
        seed.IsFavorite = true;
        seed.Rating = 9;
        _inner.Seed(user, item, seed);
        await CreateCleanup().StartAsync(CancellationToken.None);
        var policy = incognito ? PlaybackPolicy.Incognito : new PlaybackPolicy(progress, watched, history);
        var rules = new Dictionary<Guid, PlaybackPolicy> { [user.Id] = policy };
        _policies.Publish(rules);
        _policies.Publish(rules);
        var data = _inner.Persisted(user, item);
        Assert.Equal(progress ? 300 : 0, data.PlaybackPositionTicks);
        Assert.Equal(watched, data.Played);
        Assert.Equal(history ? 5 : 0, data.PlayCount);
        Assert.Equal(history ? seed.LastPlayedDate : null, data.LastPlayedDate);
        Assert.Equal(!incognito, data.IsFavorite);
        Assert.Equal(incognito ? null : 9d, data.Rating);
        Assert.Equal(1, _inner.SaveCount);
    }

    private sealed class StubIndex : IPrivacyIndex
    {
        public List<Guid> Requested { get; } = [];

        public Func<Guid, Guid[]> Query { get; set; } = _ => [];

        public Guid[] FindItems(Guid userId, PlaybackPolicy policy)
        {
            Requested.Add(userId);
            return Query(userId);
        }
    }

    private PrivacyCleanup CreateCleanup(IUserDataManager? manager = null)
        => new(
            _policies,
            manager ?? new PolicyUserDataManager(_inner, _policies, NullLogger<PolicyUserDataManager>.Instance),
            _users,
            _library,
            _index,
            NullLogger<PrivacyCleanup>.Instance);
}

using Jellyfin.Plugin.PrivatePlayback.Configuration;
using Jellyfin.Plugin.PrivatePlayback.Policies;
using Jellyfin.Plugin.PrivatePlayback.Services;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Events;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Jellyfin.Plugin.PrivatePlayback.Tests;

public sealed class Jellyfin12Tests
{
    private readonly Jellyfin.Database.Implementations.Entities.User _user = TestObjects.User("private", 1);
    private readonly Video _item = TestObjects.Video();
    private readonly PolicyRegistry _registry = new();
    private readonly FakeUserDataManager _inner = new();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReadBatchesAndResumeVersionsRespectCacheIsolation(bool protect)
    {
        var manager = CreateManager(protect ? PlaybackPolicy.FullPrivate : PlaybackPolicy.Normal);
        Assert.Null(manager.GetResumeUserData(_user, _item));
        Assert.Empty(manager.GetResumeUserDataBatch([_item], _user));
        _inner.Seed(_user, _item, TestObjects.Data(300));
        var stored = _inner.GetUserData(_user, _item);
        var single = manager.GetResumeUserData(_user, _item);
        Assert.NotNull(single);
        var batch = manager.GetResumeUserDataBatch([_item], _user)[_item.Id];
        Assert.Equal(_item.Id, batch.VersionId);
        var data = manager.GetUserDataBatch([_item], _user)[_item.Id];
        foreach (var copy in new[] { data, single.UserData, batch.UserData })
        {
            Assert.Equal(300, copy.PlaybackPositionTicks);
            Assert.Equal(protect, !ReferenceEquals(stored, copy));
        }

        data.PlaybackPositionTicks = 900;
        Assert.Equal(protect ? 300 : 900, stored.PlaybackPositionTicks);
    }

    [Theory]
    [InlineData(PolicyMode.Incognito, true)]
    [InlineData(PolicyMode.FullPrivate, false)]
    [InlineData(PolicyMode.Normal, false)]
    public void IncognitoPreservesTrackPreferencesEvenOnExplicitReset(PolicyMode mode, bool freeze)
    {
        var policy = ConfigurationValidator.ValidateAndBuild(Configuration(mode))[_user.Id];
        var manager = CreateManager(policy);
        var seed = TestObjects.Data();
        seed.AudioStreamIndex = 5;
        seed.SubtitleStreamIndex = 6;
        _inner.Seed(_user, _item, seed);
        var data = manager.GetUserData(_user, _item)!;
        data.AudioStreamIndex = 7;
        data.SubtitleStreamIndex = 8;
        manager.SaveUserData(_user, _item, data, UserDataSaveReason.PlaybackProgress, CancellationToken.None);
        Assert.Equal(freeze ? 0 : 1, _inner.SaveCount);
        manager.ResetPlaybackStreamSelections(_user, _item);
        var result = _inner.Persisted(_user, _item);
        Assert.Equal(freeze ? 5 : (int?)null, result.AudioStreamIndex);
        Assert.Equal(freeze ? 6 : (int?)null, result.SubtitleStreamIndex);
    }

    [Fact]
    public void LatePlaybackCannotOverwriteNewerFavouritesOrRating()
    {
        var manager = CreateManager(PlaybackPolicy.FullPrivate);
        var late = manager.GetUserData(_user, _item)!;
        manager.SaveUserData(_user, _item, new UpdateUserItemDataDto { IsFavorite = true, Rating = 8.5 }, UserDataSaveReason.UpdateUserData);
        late.Played = true;
        manager.SaveUserData(_user, _item, late, UserDataSaveReason.PlaybackFinished, CancellationToken.None);
        var result = _inner.Persisted(_user, _item);
        Assert.True(result.IsFavorite);
        Assert.Equal(8.5, result.Rating);
        Assert.False(result.Played);
        Assert.Equal(1, _inner.SaveCount);
    }

    [Fact]
    public void MissingBaselineNeverPersistsAnUnfilteredPrivateWrite()
    {
        var empty = Substitute.For<IUserDataManager>();
        var manager = CreateManager(PlaybackPolicy.FullPrivate, empty);
        manager.SaveUserData(_user, _item, new UpdateUserItemDataDto { Played = true }, UserDataSaveReason.TogglePlayed);
        manager.SaveUserData(_user, _item, TestObjects.Data(900), UserDataSaveReason.PlaybackProgress, CancellationToken.None);
        Assert.All(empty.ReceivedCalls(), call => Assert.Equal("GetUserData", call.GetMethodInfo().Name));
    }

    [Fact]
    public async Task OnlyTheAttributedIncognitoUserSkipsPlaybackActivity()
    {
        var consumer = Substitute.For<IEventConsumer<PlaybackStartEventArgs>>();
        var filter = new PlaybackActivityFilter<PlaybackStartEventArgs>(consumer, _registry);
        var normal = TestObjects.User("normal", 2);
        _registry.Publish(ConfigurationValidator.ValidateAndBuild(Configuration(PolicyMode.Incognito)));
        var playback = new PlaybackStartEventArgs { Users = [_user, normal] };
        await filter.OnEvent(playback);
        await consumer.DidNotReceive().OnEvent(playback);
        playback.Users.Reverse();
        await filter.OnEvent(playback);
        playback.Users.Clear();
        await filter.OnEvent(playback);
        _registry.Publish(ConfigurationValidator.ValidateAndBuild(Configuration(PolicyMode.FullPrivate)));
        playback.Users.Add(_user);
        await filter.OnEvent(playback);
        await consumer.Received(3).OnEvent(playback);
        Assert.Null(PlaybackActivityFilter<PlaybackStopEventArgs>.FindCoreConsumer(
            new ServiceCollection(), "PlaybackStopLogger", new Version(12, 4, 0, 0)));
    }

    [Fact]
    public void CleanupWritesToTheCachedVersionAndHandlesMissingUsers()
    {
        var library = Substitute.For<ILibraryManager>();
        var users = Substitute.For<IUserManager>();
        users.GetUserById(_user.Id).Returns(_user);
        var detached = new Video { Id = _item.Id };
        library.GetItemList(Arg.Is<InternalItemsQuery>(query => query.IncludeAlternateVersions)).Returns([detached]);
        library.GetItemById(_item.Id).Returns(_item);
        var manager = CreateManager(PlaybackPolicy.Incognito);
        _inner.Seed(_user, _item, TestObjects.Data(300));
        var maintenance = new PlaybackDataMaintenance(library, users, manager);
        Assert.Throws<KeyNotFoundException>(() => maintenance.Preview(Guid.NewGuid(), CancellationToken.None));
        Assert.Equal(1, maintenance.Preview(_user.Id, CancellationToken.None).AffectedItemCount);
        BaseItem? updated = null;
        manager.UserDataSaved += (_, args) => updated = args.Item;
        Assert.Equal(1, maintenance.Clear(_user.Id, CancellationToken.None).ClearedItemCount);
        Assert.Same(_item, updated);
        Assert.Equal(0, maintenance.Clear(_user.Id, CancellationToken.None).ClearedItemCount);
    }

    [Theory]
    [InlineData(false, true, true, "replaced")]
    [InlineData(true, false, true, "Invalid")]
    [InlineData(true, true, false, "unavailable")]
    [InlineData(true, true, true, "are available")]
    public void StatusExplainsPartialProtection(bool active, bool valid, bool available, string expected)
        => Assert.Contains(expected, PluginServiceRegistrator.GetStatusReason(active, valid, available), StringComparison.Ordinal);

    [Fact]
    public void FailedSaveLeavesTheLastPublishedPolicyAndFileIntact()
    {
        var directory = Directory.CreateTempSubdirectory("private-playback-config-");
        try
        {
            var paths = Substitute.For<IApplicationPaths>();
            paths.PluginsPath.Returns(directory.FullName);
            paths.PluginConfigurationsPath.Returns(directory.FullName);
            var serializer = Substitute.For<IXmlSerializer>();
            var fail = false;
            serializer.When(s => s.SerializeToFile(Arg.Any<object>(), Arg.Any<string>())).Do(call =>
            {
                File.WriteAllText(call.Arg<string>(), fail ? "partial" : "valid");
                if (fail)
                {
                    throw new IOException("test");
                }
            });
            var plugin = new PrivatePlaybackPlugin(paths, serializer, _registry, NullLogger<PrivatePlaybackPlugin>.Instance);
            var saved = Configuration(PolicyMode.Incognito);
            plugin.UpdateConfiguration(saved);
            fail = true;
            Assert.Throws<IOException>(() => plugin.UpdateConfiguration(Configuration(PolicyMode.Normal)));
            Assert.Same(saved, plugin.Configuration);
            Assert.True(_registry.GetPolicy(_user.Id).IsIncognito);
            Assert.Equal("valid", File.ReadAllText(plugin.ConfigurationFilePath));
            Assert.Single(directory.GetFiles());
            serializer.DeserializeFromFile(typeof(PluginConfiguration), plugin.ConfigurationFilePath).Returns(_ => throw new InvalidOperationException());
            _ = new PrivatePlaybackPlugin(paths, serializer, _registry, NullLogger<PrivatePlaybackPlugin>.Instance);
            Assert.False(_registry.IsValid);
            Assert.Equal(PlaybackPolicy.Normal, _registry.GetPolicy(_user.Id));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RegistrationReportsTheEffectiveManagerAndCurrentConfiguration(bool replaceLater)
    {
        IServiceCollection services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(_registry);
        services.AddSingleton<IUserDataManager, FakeUserDataManager>();
        var original = services.Single(d => d.ServiceType == typeof(IUserDataManager));
        PluginServiceRegistrator.InstallProtection(services, original, new Version(12, 4, 0, 0));
        if (replaceLater)
        {
            services.AddSingleton<IUserDataManager>(_inner);
        }

        using var provider = services.BuildServiceProvider();
        Assert.False(provider.GetRequiredService<EnforcementStatus>().IsActive);
        _registry.Publish(ConfigurationValidator.ValidateAndBuild(Configuration(PolicyMode.FullPrivate)));
        var status = provider.GetRequiredService<EnforcementStatus>();
        Assert.False(status.ActivityFilterAvailable);
        Assert.Equal(!replaceLater, status.IsActive);
        Assert.Equal("12.4.0.0", status.ServerVersion);
        Assert.Equal(!replaceLater, provider.GetRequiredService<IUserDataManager>() is PolicyUserDataManager);
    }

    [Fact]
    public async Task PlaybackFilterKeepsOtherConsumersInRegistrationOrder()
    {
        IServiceCollection services = new ServiceCollection();
        services.AddSingleton(_registry);
        var first = new StopConsumer();
        services.AddSingleton<IEventConsumer<PlaybackStopEventArgs>>(first);
        var registration = ServiceDescriptor.Scoped<IEventConsumer<PlaybackStopEventArgs>, StopConsumer>();
        services.Add(registration);
        PlaybackActivityFilter<PlaybackStopEventArgs>.Decorate(services, registration);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var consumers = scope.ServiceProvider.GetServices<IEventConsumer<PlaybackStopEventArgs>>().ToArray();
        Assert.Same(first, consumers[0]);
        Assert.IsType<PlaybackActivityFilter<PlaybackStopEventArgs>>(consumers[1]);
        var playback = new PlaybackStopEventArgs { Users = [_user] };
        _registry.Publish(ConfigurationValidator.ValidateAndBuild(Configuration(PolicyMode.Incognito)));
        await consumers[1].OnEvent(playback);
        Assert.False(playback.PlayedToCompletion);
        _registry.PublishSafeDefault();
        await consumers[1].OnEvent(playback);
        Assert.True(playback.PlayedToCompletion);
    }

    [Fact]
    public void NormalDtoAndPrivateRatingUseTheAppropriateCorePath()
    {
        var manager = CreateManager(PlaybackPolicy.Normal);
        manager.SaveUserData(_user, _item, new UpdateUserItemDataDto { Played = true }, UserDataSaveReason.TogglePlayed);
        _registry.Publish(ConfigurationValidator.ValidateAndBuild(Configuration(PolicyMode.Incognito)));
        manager.SaveUserData(_user, _item, new UpdateUserItemDataDto { Played = false, Likes = true }, UserDataSaveReason.UpdateUserRating);
        var result = manager.GetUserDataDto(_item, _user);
        Assert.NotNull(result);
        Assert.True(result.Played);
        Assert.Null(result.Rating);
        var detailed = manager.GetUserDataDto(_item, null, _user, new MediaBrowser.Controller.Dto.DtoOptions());
        Assert.Equal(result.Rating, detailed?.Rating);
    }

    [Fact]
    public void IncognitoRejectsFavouritesAndBothRatingRepresentations()
    {
        var manager = CreateManager(PlaybackPolicy.Incognito);
        var data = manager.GetUserData(_user, _item)!;
        data.IsFavorite = true;
        data.Likes = true;
        manager.SaveUserData(_user, _item, data, UserDataSaveReason.UpdateUserRating, CancellationToken.None);
        manager.SaveUserData(_user, _item, new UpdateUserItemDataDto { Likes = false, IsFavorite = true }, UserDataSaveReason.UpdateUserRating);
        manager.SaveUserData(_user, _item, new UpdateUserItemDataDto { Rating = 8.5 }, UserDataSaveReason.UpdateUserData);
        var result = _inner.Persisted(_user, _item);
        Assert.False(result.IsFavorite);
        Assert.Null(result.Rating);
        Assert.Null(result.Likes);
        Assert.Equal(0, _inner.SaveCount);
    }

    private sealed class StopConsumer : IEventConsumer<PlaybackStopEventArgs>
    {
        public Task OnEvent(PlaybackStopEventArgs eventArgs)
        {
            eventArgs.PlayedToCompletion = true;
            return Task.CompletedTask;
        }
    }

    private PluginConfiguration Configuration(PolicyMode mode)
        => new() { UserPolicies = [new UserPlaybackPolicyConfiguration { UserId = _user.Id, Mode = mode }] };

    private PolicyUserDataManager CreateManager(PlaybackPolicy policy, IUserDataManager? inner = null)
    {
        _registry.Publish(new Dictionary<Guid, PlaybackPolicy> { [_user.Id] = policy });
        return new PolicyUserDataManager(inner ?? _inner, _registry, NullLogger<PolicyUserDataManager>.Instance);
    }
}

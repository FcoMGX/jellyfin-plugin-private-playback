using Jellyfin.Plugin.PrivatePlayback.Policies;
using Jellyfin.Plugin.PrivatePlayback.Services;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Jellyfin.Plugin.PrivatePlayback.Tests;

public sealed class PluginTests
{
    [Fact]
    public void PluginMetadataAndEmbeddedPagesAreComplete()
    {
        var plugin = CreatePlugin();

        Assert.Equal("Private Playback", plugin.Name);
        Assert.Contains("playback state", plugin.Description, StringComparison.Ordinal);
        Assert.Equal(Guid.Parse("bb23ffd1-026a-4598-8133-e77ae50ccad7"), plugin.Id);
        var pages = plugin.GetPages().ToArray();
        Assert.Equal(18, pages.Length);
        Assert.Equal(18, pages.Select(page => page.Name).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal("Private Playback", pages[0].Name);
        Assert.Equal("Private Playback.js", pages[1].Name);
        Assert.All(pages, page => Assert.False(string.IsNullOrWhiteSpace(page.EmbeddedResourcePath)));
    }

    [Fact]
    public void DifferentServerVersionLeavesCoreServiceUntouched()
    {
        IServiceCollection services = new ServiceCollection();
        services.AddSingleton<IUserDataManager, FakeUserDataManager>();
        var original = services.Single(descriptor => descriptor.ServiceType == typeof(IUserDataManager));

        new PluginServiceRegistrator().RegisterServices(
            services,
            CreateApplicationHost(new Version(10, 11, 12, 0)));

        Assert.Contains(original, services);
        var status = Assert.IsType<EnforcementStatus>(services.Single(
            descriptor => descriptor.ServiceType == typeof(EnforcementStatus)).ImplementationInstance);
        Assert.False(status.IsActive);
        Assert.Contains("requires Jellyfin 12.4.0.0", status.Reason, StringComparison.Ordinal);
        Assert.Single(services, descriptor =>
            descriptor.ServiceType == typeof(IPlaybackDataMaintenance)
            && descriptor.ImplementationType == typeof(UnavailablePlaybackDataMaintenance));
    }

    [Fact]
    public void UnexpectedExactVersionDescriptorRefusesDecoration()
    {
        IServiceCollection services = new ServiceCollection();
        services.AddSingleton<IUserDataManager, FakeUserDataManager>();

        new PluginServiceRegistrator().RegisterServices(
            services,
            CreateApplicationHost(new Version(12, 4, 0, 0)));

        Assert.Single(services, descriptor =>
            descriptor.ServiceType == typeof(IUserDataManager)
            && descriptor.ImplementationType == typeof(FakeUserDataManager));
        var status = Assert.IsType<EnforcementStatus>(services.Single(
            descriptor => descriptor.ServiceType == typeof(EnforcementStatus)).ImplementationInstance);
        Assert.False(status.IsActive);
        Assert.Contains("was not found", status.Reason, StringComparison.Ordinal);
    }

    private static PrivatePlaybackPlugin CreatePlugin()
    {
        var uniquePath = Path.Combine(Path.GetTempPath(), $"private-playback-tests-{Guid.NewGuid():N}");
        var paths = Substitute.For<IApplicationPaths>();
        paths.PluginsPath.Returns(uniquePath);
        paths.PluginConfigurationsPath.Returns(uniquePath);
        return new PrivatePlaybackPlugin(
            paths,
            Substitute.For<IXmlSerializer>(),
            new PolicyRegistry(),
            NullLogger<PrivatePlaybackPlugin>.Instance);
    }

    private static IServerApplicationHost CreateApplicationHost(Version version)
    {
        var host = Substitute.For<IServerApplicationHost>();
        host.ApplicationVersion.Returns(version);
        return host;
    }
}

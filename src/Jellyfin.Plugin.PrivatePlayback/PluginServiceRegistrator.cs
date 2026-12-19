using Jellyfin.Plugin.PrivatePlayback.Services;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.PrivatePlayback;

/// <summary>
/// Installs the exact-version user-data decorator before Jellyfin builds its service provider.
/// </summary>
public sealed class PluginServiceRegistrator : IPluginServiceRegistrator
{
    private const string ExpectedImplementationType = "Emby.Server.Implementations.Library.UserDataManager";
    private static readonly Version ExpectedServerVersion = new(12, 4, 0, 0);

    /// <inheritdoc />
    public void RegisterServices(
        IServiceCollection serviceCollection,
        IServerApplicationHost applicationHost)
    {
        ArgumentNullException.ThrowIfNull(serviceCollection);
        ArgumentNullException.ThrowIfNull(applicationHost);

        serviceCollection.AddSingleton<Policies.PolicyRegistry>();

        var serverVersion = applicationHost.ApplicationVersion;
        if (serverVersion != ExpectedServerVersion)
        {
            RegisterUnavailable(
                serviceCollection,
                serverVersion,
                $"This build requires Jellyfin {ExpectedServerVersion}; detected {serverVersion}.");
            return;
        }

        var registrations = serviceCollection
            .Where(descriptor => !descriptor.IsKeyedService && descriptor.ServiceType == typeof(IUserDataManager))
            .ToArray();
        if (registrations.Length != 1
            || !IsExpectedCoreRegistration(registrations[0]))
        {
            RegisterUnavailable(
                serviceCollection,
                serverVersion,
                "The exact Jellyfin core IUserDataManager registration was not found; enforcement was not installed.");
            return;
        }

        InstallProtection(serviceCollection, registrations[0], serverVersion);
    }

    internal static void InstallProtection(
        IServiceCollection serviceCollection,
        ServiceDescriptor originalRegistration,
        Version serverVersion)
    {
        var activityAvailable = RegisterActivityFilters(serviceCollection);
        serviceCollection.AddScoped<PrivateActionsFilter>();
        serviceCollection.AddScoped<PlaybackSectionsFilter>();
        serviceCollection.Configure<Microsoft.AspNetCore.Mvc.MvcOptions>(options =>
            options.Conventions.Add(new PlaybackSectionsConvention()));
        serviceCollection.AddSingleton<Microsoft.AspNetCore.Hosting.IStartupFilter, WebControlsStartupFilter>();
        serviceCollection.Remove(originalRegistration);
        serviceCollection.AddSingleton(provider =>
            new PolicyUserDataManager(
                (IUserDataManager)ActivatorUtilities.CreateInstance(provider, originalRegistration.ImplementationType!),
                provider.GetRequiredService<Policies.PolicyRegistry>(),
                provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<PolicyUserDataManager>>()));
        serviceCollection.AddSingleton<IUserDataManager>(provider =>
            provider.GetRequiredService<PolicyUserDataManager>());
        serviceCollection.AddSingleton<IPrivacyIndex, PrivacyIndex>();
        serviceCollection.AddHostedService<PrivacyCleanup>();
        serviceCollection.AddSingleton<IPlaybackDataMaintenance, PlaybackDataMaintenance>();
        serviceCollection.AddTransient(provider =>
        {
            var active = provider.GetRequiredService<IUserDataManager>() is PolicyUserDataManager;
            var valid = provider.GetRequiredService<Policies.PolicyRegistry>().IsValid;
            return new EnforcementStatus(
                active && valid,
                GetStatusReason(active, valid, activityAvailable),
                serverVersion.ToString(),
                activityAvailable,
                provider.GetRequiredService<Policies.PolicyRegistry>().CleanupPending);
        });
    }

    internal static string GetStatusReason(bool active, bool valid, bool activityAvailable)
    {
        if (!active)
        {
            return "Another registration replaced the protected user-data service.";
        }

        if (!valid)
        {
            return "Invalid configuration. Normal Jellyfin behaviour is in effect. Restore a valid configuration.";
        }

        return activityAvailable
            ? "Jellyfin user data and Incognito playback activity filters are available."
            : "User data protection only. Incognito playback activity filtering is unavailable.";
    }

    private static bool RegisterActivityFilters(IServiceCollection services)
    {
        var start = PlaybackActivityFilter<PlaybackStartEventArgs>.FindCoreConsumer(
            services, "PlaybackStartLogger", ExpectedServerVersion);
        var stop = PlaybackActivityFilter<PlaybackStopEventArgs>.FindCoreConsumer(
            services, "PlaybackStopLogger", ExpectedServerVersion);
        if (start is null || stop is null)
        {
            return false;
        }

        PlaybackActivityFilter<PlaybackStartEventArgs>.Decorate(services, start);
        PlaybackActivityFilter<PlaybackStopEventArgs>.Decorate(services, stop);
        return true;
    }

    private static bool IsExpectedCoreRegistration(ServiceDescriptor descriptor)
    {
        var implementationType = descriptor.ImplementationType;
        return descriptor.Lifetime == ServiceLifetime.Singleton
            && implementationType?.FullName == ExpectedImplementationType
            && implementationType.Assembly.GetName().Name == "Emby.Server.Implementations"
            && implementationType.Assembly.GetName().Version == ExpectedServerVersion;
    }

    private static void RegisterUnavailable(
        IServiceCollection serviceCollection,
        Version serverVersion,
        string reason)
    {
        serviceCollection.AddSingleton<IPlaybackDataMaintenance, UnavailablePlaybackDataMaintenance>();
        serviceCollection.AddSingleton(new EnforcementStatus(
            false,
            reason,
            serverVersion.ToString()));
    }
}

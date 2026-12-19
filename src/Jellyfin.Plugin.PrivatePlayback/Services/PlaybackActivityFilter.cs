using Jellyfin.Plugin.PrivatePlayback.Policies;
using MediaBrowser.Controller.Events;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.PrivatePlayback.Services;

internal sealed class PlaybackActivityFilter<T>(
    IEventConsumer<T> inner,
    PolicyRegistry policies) : IEventConsumer<T>
    where T : PlaybackProgressEventArgs
{
    public Task OnEvent(T eventArgs)
    {
        // Both Jellyfin consumers attribute the entry to the primary user only.
        if (eventArgs.Users.Count > 0 && policies.GetPolicy(eventArgs.Users[0].Id).IsIncognito)
        {
            return Task.CompletedTask;
        }

        return inner.OnEvent(eventArgs);
    }

    internal static ServiceDescriptor? FindCoreConsumer(IServiceCollection services, string name, Version version)
    {
        var matches = services.Where(descriptor =>
            descriptor.ServiceType == typeof(IEventConsumer<T>)
            && !descriptor.IsKeyedService
            && descriptor.Lifetime == ServiceLifetime.Scoped
            && descriptor.ImplementationType is { } type
            && type.FullName == $"Jellyfin.Server.Implementations.Events.Consumers.Session.{name}"
            && type.Assembly.GetName().Name == "Jellyfin.Server.Implementations"
            && type.Assembly.GetName().Version == version).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    internal static void Decorate(IServiceCollection services, ServiceDescriptor descriptor)
    {
        var factory = ActivatorUtilities.CreateFactory(descriptor.ImplementationType!, Type.EmptyTypes);
        services[services.IndexOf(descriptor)] = ServiceDescriptor.Scoped<IEventConsumer<T>>(
            provider => new PlaybackActivityFilter<T>(
                (IEventConsumer<T>)factory(provider, null),
                provider.GetRequiredService<PolicyRegistry>()));
    }
}

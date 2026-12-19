using System.Data.Common;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.PrivatePlayback.Policies;
using MediaBrowser.Controller.Library;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.PrivatePlayback.Services;

internal sealed class PrivacyCleanup(
    PolicyRegistry policies,
    IUserDataManager manager,
    IUserManager users,
    ILibraryManager library,
    IPrivacyIndex index,
    ILogger<PrivacyCleanup> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        policies.Published += Run;
        Run();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        policies.Published -= Run;
        return Task.CompletedTask;
    }

    private void Run()
    {
        if (manager is not PolicyUserDataManager active)
        {
            return;
        }

        var pending = false;
        foreach (var id in policies.RequiringCleanup())
        {
            try
            {
                if (users.GetUserById(id) is not { } user)
                {
                    continue;
                }

                foreach (var itemId in index.FindItems(id, policies.GetPolicy(id).Cleanup))
                {
                    pending |= !TryClear(active, user, itemId);
                }
            }
            catch (Exception exception) when (IsStorageFailure(exception))
            {
                pending = true;
                logger.LogError(exception, "Could not load protected account data. Retry by saving settings or restarting.");
            }
        }

        policies.CleanupPending = pending;
    }

    private bool TryClear(PolicyUserDataManager active, User user, Guid itemId)
    {
        try
        {
            if (library.GetItemById(itemId) is not { } item)
            {
                return false;
            }

            active.ClearProtectedData(user, item);
            return true;
        }
        catch (Exception exception) when (IsStorageFailure(exception))
        {
            logger.LogError(exception, "Could not clear protected item data. Retry by saving settings or restarting.");
            return false;
        }
    }

    private static bool IsStorageFailure(Exception exception)
        => exception is IOException or DbException or DbUpdateException or InvalidOperationException
            or UnauthorizedAccessException or TimeoutException;
}

using Jellyfin.Plugin.PrivatePlayback.Policies;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.PrivatePlayback.Services;

internal sealed class ResumeCleanup(
    PolicyRegistry policies,
    IUserDataManager manager,
    IUserManager users,
    ILibraryManager library,
    IResumeIndex index,
    ILogger<ResumeCleanup> logger) : IHostedService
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
        foreach (var id in policies.WithoutProgress())
        {
            try
            {
                if (users.GetUserById(id) is not { } user)
                {
                    continue;
                }

                foreach (var itemId in index.FindItems(id))
                {
                    if (library.GetItemById(itemId) is { } item)
                    {
                        active.ClearResume(user, item);
                    }
                    else
                    {
                        pending = true;
                    }
                }
            }
            catch (Exception exception)
            {
                pending = true;
                logger.LogError(exception, "Could not finish resume cleanup. Retry by saving settings or restarting.");
            }
        }

        policies.CleanupPending = pending;
    }
}

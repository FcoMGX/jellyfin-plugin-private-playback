using Jellyfin.Plugin.PrivatePlayback.Policies;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Querying;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Jellyfin.Plugin.PrivatePlayback.Services;

internal sealed class PlaybackSectionsFilter(PolicyRegistry policies, EnforcementStatus status) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        // Preserve the controller's authorisation, error responses and other filters.
        var executed = await next().ConfigureAwait(false);
        if (!status.IsActive
            || executed.Canceled
            || executed.Exception is not null
            || executed.Result is not ObjectResult { StatusCode: null or 200 } result
            || context.ActionDescriptor is not ControllerActionDescriptor action)
        {
            return;
        }

        context.ActionArguments.TryGetValue("userId", out var requested);
        var policy = policies.ForViewer(context.HttpContext.User, requested as Guid?);
        if (policy.IsNormal)
        {
            return;
        }

        context.ActionArguments.TryGetValue("seriesId", out var series);
        Apply(result, action.MethodInfo.Name, policy, series as Guid?);
    }

    internal static void Apply(ObjectResult result, string method, PlaybackPolicy policy, Guid? series)
    {
        // Keep per-series navigation and automatic next-episode selection available.
        var hide = method switch
        {
            "GetResumeItems" or "GetResumeItemsLegacy" => !policy.RememberProgress,
            "GetNextUp" => !policy.RememberWatched && !series.HasValue,
            _ => false
        };

        if (hide && result.Value is QueryResult<BaseItemDto>)
        {
            result.Value = new QueryResult<BaseItemDto>();
        }
        else if (!policy.RecordHistory && method == "GetMovieRecommendations"
            && result.Value is IEnumerable<RecommendationDto> suggestions)
        {
            result.Value = policy.IsIncognito ? Array.Empty<RecommendationDto>() : suggestions.Where(item => item.RecommendationType is not
                (RecommendationType.SimilarToRecentlyPlayed or RecommendationType.HasActorFromRecentlyPlayed
                or RecommendationType.HasDirectorFromRecentlyPlayed)).ToArray();
        }
    }
}

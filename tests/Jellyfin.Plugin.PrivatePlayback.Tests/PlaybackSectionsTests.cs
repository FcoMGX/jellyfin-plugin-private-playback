using System.Security.Claims;
using Jellyfin.Plugin.PrivatePlayback.Policies;
using Jellyfin.Plugin.PrivatePlayback.Services;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Querying;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;

namespace Jellyfin.Plugin.PrivatePlayback.Tests;

public sealed class PlaybackSectionsTests
{
    [Theory]
    [InlineData("Jellyfin.Api.Controllers.ItemsController", "GetResumeItems", true)]
    [InlineData("Jellyfin.Api.Controllers.ItemsController", "GetResumeItemsLegacy", true)]
    [InlineData("Jellyfin.Api.Controllers.TvShowsController", "GetNextUp", true)]
    [InlineData("Jellyfin.Api.Controllers.MoviesController", "GetMovieRecommendations", true)]
    [InlineData("OtherPlugin.ItemsController", "GetResumeItems", false)]
    [InlineData("Jellyfin.Api.Controllers.ItemsController", "GetItems", false)]
    [InlineData("Jellyfin.Api.Controllers.TvShowsController", "GetEpisodes", false)]
    [InlineData("Jellyfin.Api.Controllers.MoviesController", "GetMovie", false)]
    public void ConventionOnlyTargetsSpecificJellyfinFeeds(string type, string method, bool expected)
        => Assert.Equal(expected, PlaybackSectionsConvention.Supports(type, method));

    [Theory]
    [InlineData(true, true, true, 200, true)]
    [InlineData(false, true, true, 200, false)]
    [InlineData(true, false, true, 200, false)]
    [InlineData(true, true, false, 200, false)]
    [InlineData(true, true, true, 403, false)]
    public async Task FilterRespectsCoreErrorsNormalProfilesAndCrossAccountRequests(
        bool active,
        bool protect,
        bool own,
        int statusCode,
        bool hide)
    {
        var user = Guid.NewGuid();
        var policies = new PolicyRegistry();
        policies.Publish(new Dictionary<Guid, PlaybackPolicy> { [user] = protect ? PlaybackPolicy.Incognito : PlaybackPolicy.Normal });
        var filter = new PlaybackSectionsFilter(policies, new EnforcementStatus(active, string.Empty, "12.4.0.0"));
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("Jellyfin-UserId", user.ToString())]))
        };
        var descriptor = new ControllerActionDescriptor { MethodInfo = typeof(IFeed).GetMethod(nameof(IFeed.GetNextUp))! };
        var action = new ActionContext(http, new RouteData(), descriptor);
        var arguments = new Dictionary<string, object?> { ["userId"] = own ? user : Guid.NewGuid() };
        var controller = new object();
        var executing = new ActionExecutingContext(action, [], arguments, controller);
        var original = new QueryResult<BaseItemDto>([new BaseItemDto()]);
        var result = new ObjectResult(original) { StatusCode = statusCode };
        var executed = new ActionExecutedContext(action, [], controller) { Result = result };
        await filter.OnActionExecutionAsync(executing, () => Task.FromResult(executed));
        var returned = Assert.IsType<QueryResult<BaseItemDto>>(result.Value);
        Assert.Equal(hide ? 0 : 1, returned.TotalRecordCount);
        Assert.Equal(hide, !ReferenceEquals(original, returned));
        Assert.Single(original.Items);
    }

    [Fact]
    public void KeepFavouritesAndRemoveOnlyPlaybackRecommendations()
    {
        var entries = Enum.GetValues<RecommendationType>()
            .Select(type => new RecommendationDto { RecommendationType = type }).ToArray();
        var result = new OkObjectResult(entries);
        PlaybackSectionsFilter.Apply(result, "GetMovieRecommendations", new PlaybackPolicy(false, false, true), null);
        Assert.Same(entries, result.Value);
        PlaybackSectionsFilter.Apply(result, "GetMovieRecommendations", PlaybackPolicy.Incognito, null);
        var filtered = Assert.IsType<RecommendationDto[]>(result.Value);
        Assert.Equal(
            [RecommendationType.SimilarToLikedItem, RecommendationType.HasLikedDirector, RecommendationType.HasLikedActor],
            filtered.Select(item => item.RecommendationType));
    }

    [Fact]
    public void CustomSettingsRetainSeriesNavigationAndSeparateResumeFromWatched()
    {
        var data = new QueryResult<BaseItemDto>([new BaseItemDto()]);
        var result = new OkObjectResult(data);
        PlaybackSectionsFilter.Apply(result, "GetNextUp", PlaybackPolicy.Incognito, Guid.NewGuid());
        Assert.Same(data, result.Value);
        var custom = new PlaybackPolicy(false, true, true);
        PlaybackSectionsFilter.Apply(result, "GetNextUp", custom, null);
        Assert.Same(data, result.Value);
        PlaybackSectionsFilter.Apply(result, "GetResumeItems", custom, null);
        Assert.Empty(Assert.IsType<QueryResult<BaseItemDto>>(result.Value).Items);
    }

    private interface IFeed
    {
        void GetNextUp();
    }
}

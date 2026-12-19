using Jellyfin.Plugin.PrivatePlayback.Policies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Jellyfin.Plugin.PrivatePlayback.Services;

internal sealed class PrivateActionsFilter(PolicyRegistry policies, EnforcementStatus status) : IAsyncActionFilter
{
    internal static bool Supports(string? controller, string method)
        => (controller, method) is
            ("Jellyfin.Api.Controllers.UserLibraryController",
                "MarkFavoriteItem" or "MarkFavoriteItemLegacy" or "UnmarkFavoriteItem" or "UnmarkFavoriteItemLegacy"
                or "UpdateUserItemRating" or "UpdateUserItemRatingLegacy" or "DeleteUserItemRating" or "DeleteUserItemRatingLegacy")
            or ("Jellyfin.Api.Controllers.PlaystateController",
                "MarkPlayedItem" or "MarkPlayedItemLegacy" or "MarkUnplayedItem" or "MarkUnplayedItemLegacy")
            or ("Jellyfin.Api.Controllers.ItemsController", "UpdateItemUserData" or "UpdateItemUserDataLegacy")
            or ("Jellyfin.Api.Controllers.PlaylistsController",
                "CreatePlaylist" or "UpdatePlaylist" or "AddItemToPlaylist" or "MoveItem" or "RemoveItemFromPlaylist")
            or ("Jellyfin.Api.Controllers.CollectionController", "CreateCollection" or "AddToCollection" or "RemoveFromCollection");

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        // This is an actor restriction. The data manager separately protects the target account.
        if (status.IsActive && policies.ForViewer(context.HttpContext.User).IsIncognito)
        {
            context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
            return;
        }

        await next().ConfigureAwait(false);
    }
}

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace Jellyfin.Plugin.PrivatePlayback.Services;

internal sealed class PlaybackSectionsConvention : IApplicationModelConvention
{
    public void Apply(ApplicationModel application)
    {
        foreach (var controller in application.Controllers)
        {
            var type = controller.ControllerType;
            if (type.Assembly.GetName().Name != "Jellyfin.Api")
            {
                continue;
            }

            foreach (var action in controller.Actions)
            {
                if (Supports(type.FullName, action.ActionMethod.Name))
                {
                    action.Filters.Add(new ServiceFilterAttribute(typeof(PlaybackSectionsFilter)));
                }
                else if (PrivateActionsFilter.Supports(type.FullName, action.ActionMethod.Name))
                {
                    action.Filters.Add(new ServiceFilterAttribute(typeof(PrivateActionsFilter)));
                }
            }
        }
    }

    internal static bool Supports(string? controller, string method)
        => (controller, method) is
            ("Jellyfin.Api.Controllers.ItemsController", "GetResumeItems" or "GetResumeItemsLegacy")
            or ("Jellyfin.Api.Controllers.TvShowsController", "GetNextUp")
            or ("Jellyfin.Api.Controllers.MoviesController", "GetMovieRecommendations");
}

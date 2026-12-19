using Jellyfin.Plugin.PrivatePlayback.Policies;
using Jellyfin.Plugin.PrivatePlayback.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.PrivatePlayback.Api;

/// <summary>Returns only the current user's watched-control visibility.</summary>
[ApiController]
[Authorize]
[Route("PrivatePlayback/Me")]
public sealed class WebControlsController(PolicyRegistry policies, EnforcementStatus status) : ControllerBase
{
    /// <summary>Indicates whether the signed-in user has protected watched state.</summary>
    /// <returns>True when the client should hide watched actions.</returns>
    [HttpGet("HideWatched")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public bool HideWatched()
        => status.IsActive
            && Guid.TryParse(User.FindFirst("Jellyfin-UserId")?.Value, out var userId)
            && userId != Guid.Empty
            && !policies.GetPolicy(userId).RememberWatched;
}

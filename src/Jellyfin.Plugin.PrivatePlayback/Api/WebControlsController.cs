using Jellyfin.Plugin.PrivatePlayback.Policies;
using Jellyfin.Plugin.PrivatePlayback.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.PrivatePlayback.Api;

/// <summary>Returns only the current user's playback control visibility.</summary>
[ApiController]
[Authorize]
[Route("PrivatePlayback/Me")]
public sealed class WebControlsController(PolicyRegistry policies, EnforcementStatus status) : ControllerBase
{
    /// <summary>Returns the presentation settings for this account only.</summary>
    /// <returns>Visibility switches for watched controls and playback sections.</returns>
    [HttpGet("Controls")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public PlaybackVisibility GetControls()
    {
        var policy = status.IsActive ? policies.ForViewer(User) : PlaybackPolicy.Normal;
        return new PlaybackVisibility(!policy.RememberWatched, !policy.RememberProgress, !policy.RecordHistory, policy.IsIncognito);
    }
}

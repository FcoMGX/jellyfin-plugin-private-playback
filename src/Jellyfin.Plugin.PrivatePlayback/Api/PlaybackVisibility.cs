namespace Jellyfin.Plugin.PrivatePlayback.Api;

/// <summary>Web presentation settings for the current account.</summary>
/// <param name="HideWatched">Hide watched actions and Next Up.</param>
/// <param name="HideResume">Hide Continue Watching, Listening and Reading.</param>
/// <param name="HideHistory">Hide recent and frequent playback lists.</param>
/// <param name="IsIncognito">Hide actions for personal marks and saved lists.</param>
public sealed record PlaybackVisibility(bool HideWatched, bool HideResume, bool HideHistory, bool IsIncognito = false);

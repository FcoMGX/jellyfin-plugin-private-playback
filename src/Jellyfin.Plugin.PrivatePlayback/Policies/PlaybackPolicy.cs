namespace Jellyfin.Plugin.PrivatePlayback.Policies;

/// <summary>
/// Represents the effective persistence switches for a user.
/// </summary>
/// <param name="RememberProgress">Whether resume progress may be persisted.</param>
/// <param name="RememberWatched">Whether watched state may be persisted.</param>
/// <param name="RecordHistory">Whether play count and last-played date may be persisted.</param>
public readonly record struct PlaybackPolicy(
    bool RememberProgress,
    bool RememberWatched,
    bool RecordHistory)
{
    /// <summary>Gets a policy that preserves unmodified Jellyfin behaviour.</summary>
    public static PlaybackPolicy Normal { get; } = new(true, true, true);

    /// <summary>Gets a policy that protects every supported playback field.</summary>
    public static PlaybackPolicy FullPrivate { get; } = new(false, false, false);

    /// <summary>Gets the opt-in policy for playback without track or dashboard activity records.</summary>
    public static PlaybackPolicy Incognito { get; } = FullPrivate with { IsIncognito = true };

    /// <summary>Gets a value indicating whether the additional playback protections are enabled.</summary>
    public bool IsIncognito { get; private init; }

    // A package update must not silently expand the destructive scope of a 1.x policy.
    internal bool LegacyCleanup { get; init; }

    internal PlaybackPolicy Cleanup => LegacyCleanup ? new(RememberProgress, true, true) : this;

    /// <summary>Gets a value indicating whether no field is protected.</summary>
    public bool IsNormal => !IsIncognito && RememberProgress && RememberWatched && RecordHistory;
}

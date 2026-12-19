using System.Security.Claims;

namespace Jellyfin.Plugin.PrivatePlayback.Policies;

/// <summary>
/// Publishes immutable-by-convention policy snapshots for the playback hot path.
/// </summary>
public sealed class PolicyRegistry
{
    private IReadOnlyDictionary<Guid, PlaybackPolicy>? _snapshot;

    internal event Action? Published;

    internal bool CleanupPending { get; set; }

    /// <summary>Gets a value indicating whether a valid configuration was loaded.</summary>
    public bool IsValid => Volatile.Read(ref _snapshot) is not null;

    internal PlaybackPolicy ForViewer(ClaimsPrincipal viewer, Guid? requested = null)
        => Guid.TryParse(viewer.FindFirst("Jellyfin-UserId")?.Value, out var userId)
            && userId != Guid.Empty && (!requested.HasValue || requested == userId)
                ? GetPolicy(userId)
                : PlaybackPolicy.Normal;

    internal Guid[] RequiringCleanup()
        => Volatile.Read(ref _snapshot)?.Where(pair => !pair.Value.Cleanup.IsNormal)
            .Select(pair => pair.Key).ToArray() ?? [];

    /// <summary>Gets the effective policy for a user.</summary>
    /// <param name="userId">The immutable Jellyfin user id.</param>
    /// <returns>The configured policy or normal behaviour.</returns>
    public PlaybackPolicy GetPolicy(Guid userId)
    {
        var snapshot = Volatile.Read(ref _snapshot);
        return snapshot is not null && snapshot.TryGetValue(userId, out var policy)
            ? policy
            : PlaybackPolicy.Normal;
    }

    /// <summary>Atomically publishes a validated policy snapshot.</summary>
    /// <param name="policies">The validated policies.</param>
    public void Publish(IReadOnlyDictionary<Guid, PlaybackPolicy> policies)
    {
        ArgumentNullException.ThrowIfNull(policies);
        var copy = new Dictionary<Guid, PlaybackPolicy>(policies);
        Volatile.Write(ref _snapshot, copy);
        Published?.Invoke();
    }

    /// <summary>Atomically restores the fail-safe normal-behaviour snapshot.</summary>
    public void PublishSafeDefault()
        => Volatile.Write(ref _snapshot, null);
}

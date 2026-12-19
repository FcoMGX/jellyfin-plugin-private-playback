using System.Threading;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.PrivatePlayback.Policies;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.PrivatePlayback.Services;

internal sealed class PolicyUserDataManager : IUserDataManager
{
    private const int LockStripeCount = 512;
    private readonly IUserDataManager _inner;
    private readonly ILogger<PolicyUserDataManager> _logger;
    private readonly PolicyRegistry _policies;
    private readonly Lock[] _lockStripes;

    public PolicyUserDataManager(
        IUserDataManager inner,
        PolicyRegistry policies,
        ILogger<PolicyUserDataManager> logger)
    {
        _inner = inner;
        _policies = policies;
        _logger = logger;
        _lockStripes = new Lock[LockStripeCount];
        for (var index = 0; index < _lockStripes.Length; index++)
        {
            _lockStripes[index] = new Lock();
        }
    }

    public event EventHandler<UserDataSaveEventArgs>? UserDataSaved
    {
        add => _inner.UserDataSaved += value;
        remove => _inner.UserDataSaved -= value;
    }

    public void SaveUserData(
        User user,
        BaseItem item,
        UserItemData userData,
        UserDataSaveReason reason,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(userData);

        var policy = _policies.GetPolicy(user.Id);
        if (policy.IsNormal)
        {
            _inner.SaveUserData(user, item, userData, reason, cancellationToken);
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();
        lock (GetLock(user.Id, item.Id))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var baseline = _inner.GetUserData(user, item);
            if (baseline is null)
            {
                _logger.LogWarning("Jellyfin returned no user data baseline. Protected write skipped.");
                return;
            }

            // Playback events carry a potentially stale copy of favourites and ratings.
            var candidate = Clone(userData);
            if (reason is UserDataSaveReason.PlaybackStart or UserDataSaveReason.PlaybackProgress or UserDataSaveReason.PlaybackFinished)
            {
                candidate.IsFavorite = baseline.IsFavorite;
                candidate.Rating = baseline.Rating;
            }

            var filtered = Filter(candidate, baseline, policy);
            if (!PersistedValuesEqual(filtered, baseline))
            {
                _inner.SaveUserData(user, item, filtered, reason, cancellationToken);
            }
        }
    }

    public void SaveUserData(
        User user,
        BaseItem item,
        UpdateUserItemDataDto userDataDto,
        UserDataSaveReason reason)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(userDataDto);

        var policy = _policies.GetPolicy(user.Id);
        if (policy.IsNormal)
        {
            _inner.SaveUserData(user, item, userDataDto, reason);
            return;
        }

        lock (GetLock(user.Id, item.Id))
        {
            var baseline = _inner.GetUserData(user, item);
            if (baseline is null)
            {
                _logger.LogWarning("Jellyfin returned no user data baseline. Protected write skipped.");
                return;
            }

            var candidate = Clone(baseline);
            Apply(userDataDto, candidate);
            var filtered = Filter(candidate, baseline, policy);
            if (!PersistedValuesEqual(filtered, baseline))
            {
                _inner.SaveUserData(user, item, filtered, reason, CancellationToken.None);
            }
        }
    }

    public UserItemData? GetUserData(User user, BaseItem item)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(item);

        var data = _inner.GetUserData(user, item);
        return data is null || _policies.GetPolicy(user.Id).IsNormal
            ? data
            : Clone(data);
    }

    public Dictionary<Guid, UserItemData> GetUserDataBatch(IReadOnlyList<BaseItem> items, User user)
    {
        var batch = _inner.GetUserDataBatch(items, user);
        return _policies.GetPolicy(user.Id).IsNormal
            ? batch
            : batch.ToDictionary(pair => pair.Key, pair => Clone(pair.Value));
    }

    public VersionResumeData? GetResumeUserData(User user, BaseItem item)
    {
        var resume = _inner.GetResumeUserData(user, item);
        return resume is null || _policies.GetPolicy(user.Id).IsNormal ? resume : CopyResume(resume);
    }

    public IReadOnlyDictionary<Guid, VersionResumeData> GetResumeUserDataBatch(IReadOnlyList<BaseItem> items, User user)
    {
        var batch = _inner.GetResumeUserDataBatch(items, user);
        return _policies.GetPolicy(user.Id).IsNormal
            ? batch
            : batch.ToDictionary(pair => pair.Key, pair => CopyResume(pair.Value));
    }

    public void ResetPlaybackStreamSelections(User user, BaseItem item)
    {
        if (_policies.GetPolicy(user.Id).IsNormal)
        {
            _inner.ResetPlaybackStreamSelections(user, item);
            return;
        }

        lock (GetLock(user.Id, item.Id))
        {
            if (!_policies.GetPolicy(user.Id).IsIncognito)
            {
                _inner.ResetPlaybackStreamSelections(user, item);
            }
        }
    }

    private static VersionResumeData CopyResume(VersionResumeData resume)
        => resume with { UserData = Clone(resume.UserData) };

    public UserItemDataDto? GetUserDataDto(BaseItem item, User user)
        => _inner.GetUserDataDto(item, user);

    public UserItemDataDto? GetUserDataDto(
        BaseItem item,
        BaseItemDto? itemDto,
        User user,
        DtoOptions options)
        => _inner.GetUserDataDto(item, itemDto, user, options);

    public bool UpdatePlayState(BaseItem item, UserItemData data, long? reportedPositionTicks)
        => _inner.UpdatePlayState(item, data, reportedPositionTicks);

    internal bool HasPersistedPlaybackData(
        User user,
        BaseItem item,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (GetLock(user.Id, item.Id))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var existing = _inner.GetUserData(user, item);
            return existing is not null && ContainsPlaybackData(existing);
        }
    }

    internal void ClearProtectedData(User user, BaseItem item)
    {
        lock (GetLock(user.Id, item.Id))
        {
            var policy = _policies.GetPolicy(user.Id).Cleanup;
            if (policy.IsNormal)
            {
                return;
            }

            var existing = _inner.GetUserData(user, item)
                ?? throw new InvalidOperationException("Jellyfin did not provide the current playback record.");
            var cleared = Clone(existing);
            if (!policy.RememberProgress)
            {
                cleared.PlaybackPositionTicks = 0;
            }

            if (!policy.RememberWatched)
            {
                cleared.Played = false;
            }

            if (!policy.RecordHistory)
            {
                cleared.PlayCount = 0;
                cleared.LastPlayedDate = null;
            }

            if (policy.IsIncognito)
            {
                cleared.IsFavorite = false;
                cleared.Rating = null;
                cleared.AudioStreamIndex = null;
                cleared.SubtitleStreamIndex = null;
            }

            if (!PersistedValuesEqual(cleared, existing))
            {
                _inner.SaveUserData(user, item, cleared, UserDataSaveReason.UpdateUserData, CancellationToken.None);
            }
        }
    }

    internal bool ClearPersistedPlaybackData(
        User user,
        BaseItem item,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (GetLock(user.Id, item.Id))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var existing = _inner.GetUserData(user, item);
            if (existing is null || !ContainsPlaybackData(existing))
            {
                return false;
            }

            var cleared = Clone(existing);
            cleared.PlaybackPositionTicks = 0;
            cleared.PlayCount = 0;
            cleared.LastPlayedDate = null;
            cleared.Played = false;
            _inner.SaveUserData(
                user,
                item,
                cleared,
                UserDataSaveReason.UpdateUserData,
                cancellationToken);
            return true;
        }
    }

    internal static UserItemData Clone(UserItemData source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new UserItemData
        {
            Key = source.Key,
            AudioStreamIndex = source.AudioStreamIndex,
            IsFavorite = source.IsFavorite,
            LastPlayedDate = source.LastPlayedDate,
            PlaybackPositionTicks = source.PlaybackPositionTicks,
            PlayCount = source.PlayCount,
            Played = source.Played,
            Rating = source.Rating,
            SubtitleStreamIndex = source.SubtitleStreamIndex
        };
    }

    internal static bool PersistedValuesEqual(UserItemData left, UserItemData right)
        => left.AudioStreamIndex == right.AudioStreamIndex
            && left.IsFavorite == right.IsFavorite
            && left.LastPlayedDate == right.LastPlayedDate
            && left.PlaybackPositionTicks == right.PlaybackPositionTicks
            && left.PlayCount == right.PlayCount
            && left.Played == right.Played
            && Nullable.Equals(left.Rating, right.Rating)
            && left.SubtitleStreamIndex == right.SubtitleStreamIndex;

    private static bool ContainsPlaybackData(UserItemData data)
        => data.PlaybackPositionTicks != 0
            || data.PlayCount != 0
            || data.LastPlayedDate.HasValue
            || data.Played;

    private static void Apply(UpdateUserItemDataDto source, UserItemData target)
    {
        if (source.PlaybackPositionTicks.HasValue)
        {
            target.PlaybackPositionTicks = source.PlaybackPositionTicks.Value;
        }

        if (source.PlayCount.HasValue)
        {
            target.PlayCount = source.PlayCount.Value;
        }

        if (source.IsFavorite.HasValue)
        {
            target.IsFavorite = source.IsFavorite.Value;
        }

        if (source.Likes.HasValue)
        {
            target.Likes = source.Likes.Value;
        }

        if (source.Played.HasValue)
        {
            target.Played = source.Played.Value;
        }

        if (source.LastPlayedDate.HasValue)
        {
            target.LastPlayedDate = source.LastPlayedDate.Value;
        }

        if (source.Rating.HasValue)
        {
            target.Rating = source.Rating.Value;
        }
    }

    private static UserItemData Filter(
        UserItemData candidate,
        UserItemData baseline,
        PlaybackPolicy policy)
    {
        if (policy.IsIncognito)
        {
            candidate.IsFavorite = baseline.IsFavorite;
            candidate.Rating = baseline.Rating;
            candidate.AudioStreamIndex = baseline.AudioStreamIndex;
            candidate.SubtitleStreamIndex = baseline.SubtitleStreamIndex;
        }

        if (!policy.RememberProgress)
        {
            candidate.PlaybackPositionTicks = 0;
        }

        if (!policy.RememberWatched)
        {
            candidate.Played = baseline.Played;
        }

        if (!policy.RecordHistory)
        {
            candidate.PlayCount = baseline.PlayCount;
            candidate.LastPlayedDate = baseline.LastPlayedDate;
        }

        return candidate;
    }

    private Lock GetLock(Guid userId, Guid itemId)
    {
        var hash = HashCode.Combine(userId, itemId) & int.MaxValue;
        return _lockStripes[hash % _lockStripes.Length];
    }
}

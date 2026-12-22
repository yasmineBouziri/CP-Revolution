using CpHub.Contracts;
using CpHub.Infrastructure.Shared.Time;
using CpHub.Modules.Progress.Domain;
using CpHub.SharedKernel;
using Microsoft.Extensions.Logging;

namespace CpHub.Modules.Progress.Application;

/// <summary>
/// Contract <see cref="IActivityRecorder"/> (spec 8.4): record once per (kind, key), add to the Tunis day,
/// refresh the streak, then evaluate the badge rules and tell the user about a new badge.
/// </summary>
internal sealed class ActivityRecorder(
    IProgressStore store,
    IEnumerable<IBadgeRule> badgeRules,
    IClock clock,
    IServiceProvider services,
    ILogger<ActivityRecorder> logger) : IActivityRecorder
{
    public Task RecordAsync(int userId, string kind, string key, int points, CancellationToken ct = default)
        => RecordAtAsync(userId, kind, key, points, clock.UtcNow, ct);

    /// <summary>Same as <see cref="RecordAsync"/> with the real time of the activity (synced submissions are in the past).</summary>
    public async Task<bool> RecordAtAsync(int userId, string kind, string key, int points, DateTime occurredAtUtc, CancellationToken ct = default)
    {
        if (userId <= 0 || string.IsNullOrWhiteSpace(kind) || string.IsNullOrWhiteSpace(key))
            return false;

        var activity = new Activity(userId, kind.Trim(), key.Trim(), Math.Max(0, points), occurredAtUtc,
            DateOnly.FromDateTime(SystemClock.ToTunis(occurredAtUtc)));
        if (!await store.TryAddActivityAsync(activity, ct))
            return false; // already counted

        await AwardBadgesAsync(userId, ct);
        return true;
    }

    internal async Task<ProgressSnapshot> SnapshotAsync(int userId, CancellationToken ct)
    {
        var activities = await store.ActivitiesAsync(userId, ct);
        var streak = StreakCalculator.Compute(
            activities.Where(a => !ActivityKinds.NotForStreak.Contains(a.Kind)).Select(a => a.TunisDate), clock.TunisToday);
        return new ProgressSnapshot(userId, streak, activities.Sum(a => a.Points),
            activities.GroupBy(a => a.Kind).ToDictionary(g => g.Key, g => g.Count()));
    }

    private async Task AwardBadgesAsync(int userId, CancellationToken ct)
    {
        var snapshot = await SnapshotAsync(userId, ct);
        var owned = (await store.BadgesAsync(userId, ct)).Select(b => b.Code).ToHashSet();

        foreach (var rule in badgeRules.Where(r => !owned.Contains(r.Code) && r.IsEarned(snapshot)))
        {
            await store.AddBadgeAsync(new UserBadge(userId, rule.Code, clock.UtcNow), ct);
            if (services.GetService(typeof(INotificationService)) is INotificationService notifications)
            {
                try
                {
                    await notifications.SendAsync(new NotificationRequest(userId, "badge", $"New badge: {rule.Name}", rule.Description, "/progress/accounts"), ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "Badge notification failed for user {UserId}", userId);
                }
            }
        }
    }
}

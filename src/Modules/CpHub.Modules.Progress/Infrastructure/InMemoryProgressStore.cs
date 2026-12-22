using CpHub.Modules.Progress.Application;
using CpHub.Modules.Progress.Domain;

namespace CpHub.Modules.Progress.Infrastructure;

/// <summary>Singleton development store with the same uniqueness rules as the prg_* tables (spec 7.9).</summary>
internal sealed class InMemoryProgressStore : IProgressStore
{
    private readonly object _gate = new();
    private readonly List<LinkedAccount> _accounts = [];
    private readonly Dictionary<(string Kind, string Key), Activity> _activities = [];
    private readonly List<UserBadge> _badges = [];
    private int _nextAccountId = 1;

    public Task<LinkedAccount?> GetAccountAsync(int userId, string platform, CancellationToken ct = default)
    {
        lock (_gate) return Task.FromResult(_accounts.FirstOrDefault(a => a.UserId == userId && a.Platform == platform));
    }

    public Task<LinkedAccount?> FindAccountByHandleAsync(string platform, string handle, CancellationToken ct = default)
    {
        lock (_gate)
            return Task.FromResult(_accounts.FirstOrDefault(a => a.Platform == platform && string.Equals(a.Handle, handle, StringComparison.OrdinalIgnoreCase)));
    }

    public Task<LinkedAccount> AddAccountAsync(int userId, string platform, string handle, string code, CancellationToken ct = default)
    {
        lock (_gate)
        {
            if (_accounts.Any(a => a.Platform == platform && string.Equals(a.Handle, handle, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Handle already linked"); // unique (Platform, Handle)
            var account = new LinkedAccount { Id = _nextAccountId++, UserId = userId, Platform = platform, Handle = handle, VerificationCode = code };
            _accounts.Add(account);
            return Task.FromResult(account);
        }
    }

    public Task UpdateAccountAsync(LinkedAccount account, CancellationToken ct = default) => Task.CompletedTask; // same instance

    public Task RemoveAccountAsync(int userId, string platform, CancellationToken ct = default)
    {
        lock (_gate) _accounts.RemoveAll(a => a.UserId == userId && a.Platform == platform);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<LinkedAccount>> VerifiedAccountsAsync(string platform, CancellationToken ct = default)
    {
        lock (_gate) return Task.FromResult<IReadOnlyList<LinkedAccount>>(_accounts.Where(a => a.Platform == platform && a.IsVerified).ToList());
    }

    public Task<bool> TryAddActivityAsync(Activity activity, CancellationToken ct = default)
    {
        lock (_gate) return Task.FromResult(_activities.TryAdd((activity.Kind, activity.SourceKey), activity));
    }

    public Task<IReadOnlyList<Activity>> ActivitiesAsync(int userId, CancellationToken ct = default)
    {
        lock (_gate) return Task.FromResult<IReadOnlyList<Activity>>(_activities.Values.Where(a => a.UserId == userId).ToList());
    }

    public Task<IReadOnlyList<DailyActivity>> DailyAsync(int userId, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<DailyActivity>>(_activities.Values
                .Where(a => a.UserId == userId && a.TunisDate >= from && a.TunisDate <= to && !ActivityKinds.NotForStreak.Contains(a.Kind))
                .GroupBy(a => a.TunisDate)
                .Select(g => new DailyActivity(userId, g.Key, g.Count(), g.Sum(a => a.Points)))
                .ToList());
    }

    public Task<IReadOnlyList<(int UserId, int Points)>> PointsBetweenAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<(int, int)>>(_activities.Values
                .Where(a => a.TunisDate >= from && a.TunisDate <= to)
                .GroupBy(a => a.UserId)
                .Select(g => (g.Key, g.Sum(a => a.Points)))
                .ToList());
    }

    public Task<IReadOnlyList<UserBadge>> BadgesAsync(int userId, CancellationToken ct = default)
    {
        lock (_gate) return Task.FromResult<IReadOnlyList<UserBadge>>(_badges.Where(b => b.UserId == userId).ToList());
    }

    public Task AddBadgeAsync(UserBadge badge, CancellationToken ct = default)
    {
        lock (_gate)
            if (!_badges.Any(b => b.UserId == badge.UserId && b.Code == badge.Code))
                _badges.Add(badge);
        return Task.CompletedTask;
    }
}

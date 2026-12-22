using System.Globalization;
using CpHub.Contracts;
using CpHub.Modules.Progress.Domain;
using CpHub.Modules.Progress.Web.ViewModels;
using CpHub.SharedKernel;
using Microsoft.Extensions.Options;

namespace CpHub.Modules.Progress.Application;

/// <summary>All read models of the module. Each method builds one ViewModel (screen contract).</summary>
internal sealed class ProgressQueries(
    IProgressStore store,
    ActivityRecorder recorder,
    IEnumerable<IBadgeRule> badgeRules,
    IClock clock,
    IOptions<ProgressOptions> options,
    IServiceProvider services)
{
    public async Task<ProgressTilesVm> TilesAsync(int userId, CancellationToken ct = default)
    {
        var s = await recorder.SnapshotAsync(userId, ct);
        return new ProgressTilesVm(s.Streak.Current, s.Streak.Longest, s.Xp, s.Solved);
    }

    public async Task<HeatmapVm> HeatmapAsync(int userId, CancellationToken ct = default)
    {
        var weeks = Math.Clamp(options.Value.HeatmapWeeks, 1, 53);
        var to = clock.TunisToday;
        var from = to.AddDays(-(weeks * 7) + 1);
        var byDay = (await store.DailyAsync(userId, from, to, ct)).ToDictionary(d => d.Date, d => d.Count);

        var cells = new List<HeatmapCellVm>(weeks * 7);
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            var count = byDay.GetValueOrDefault(d);
            cells.Add(new HeatmapCellVm(d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), count, Intensity(count)));
        }
        return new HeatmapVm(weeks, byDay.Count(kv => kv.Value > 0), cells);
    }

    internal static int Intensity(int count) => count switch { <= 0 => 0, 1 => 1, <= 3 => 2, <= 6 => 3, _ => 4 };

    public async Task<BadgesVm> BadgesAsync(int userId, CancellationToken ct = default)
    {
        var owned = (await store.BadgesAsync(userId, ct)).ToDictionary(b => b.Code);
        return new BadgesVm(badgeRules.Select(r => new BadgeVm(r.Code, r.Name, r.Description, owned.ContainsKey(r.Code),
            owned.TryGetValue(r.Code, out var b) ? b.EarnedAtUtc.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : null)).ToList());
    }

    public async Task<LinkedAccountsVm> AccountsAsync(int userId, bool canManage, CancellationToken ct = default)
    {
        var cf = await store.GetAccountAsync(userId, Platforms.Codeforces, ct);
        var rows = new List<LinkedAccountRowVm>
        {
            cf is null
                ? new(Platforms.Codeforces, null, "NotLinked", null, null, null)
                : new(Platforms.Codeforces, cf.Handle, cf.IsVerified ? "Verified" : "Pending",
                    canManage && !cf.IsVerified ? cf.VerificationCode : null,
                    cf.LastSyncedAt?.ToString("d MMM HH:mm 'UTC'", CultureInfo.InvariantCulture),
                    $"https://codeforces.com/profile/{Uri.EscapeDataString(cf.Handle)}"),
            new("AtCoder", null, "Later", null, null, null),
            new("LeetCode", null, "Later", null, null, null)
        };
        return new LinkedAccountsVm(rows, canManage);
    }

    public async Task<WeeklyRankingVm> WeeklyRankingAsync(int? viewerId, CancellationToken ct = default)
    {
        var to = clock.TunisToday;
        var top = (await store.PointsBetweenAsync(to.AddDays(-6), to, ct))
            .Where(p => p.Points > 0)
            .OrderByDescending(p => p.Points).ThenBy(p => p.UserId)
            .Take(options.Value.RankingSize)
            .ToList();

        var names = new Dictionary<int, UserSummary>();
        if (top.Count > 0 && services.GetService(typeof(IUserDirectory)) is IUserDirectory directory)
            foreach (var u in await directory.GetManyAsync(top.Select(t => t.UserId), ct))
                names[u.Id] = u;

        return new WeeklyRankingVm(top.Select((t, i) =>
        {
            var name = names.TryGetValue(t.UserId, out var u) ? u.DisplayName : $"Member {t.UserId}";
            var initials = u?.Initials ?? "CP";
            return new RankingRowVm(i + 1, t.UserId, name, initials, t.Points, t.UserId == viewerId);
        }).ToList());
    }
}

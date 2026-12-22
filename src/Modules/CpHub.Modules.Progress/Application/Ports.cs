using CpHub.Modules.Progress.Domain;

namespace CpHub.Modules.Progress.Application;

/// <summary>Progress data (prg_* tables). In memory now; an EF Core ProgressDbContext later, same interface.</summary>
internal interface IProgressStore
{
    // linked accounts
    Task<LinkedAccount?> GetAccountAsync(int userId, string platform, CancellationToken ct = default);
    Task<LinkedAccount?> FindAccountByHandleAsync(string platform, string handle, CancellationToken ct = default);
    Task<LinkedAccount> AddAccountAsync(int userId, string platform, string handle, string code, CancellationToken ct = default);
    Task UpdateAccountAsync(LinkedAccount account, CancellationToken ct = default);
    Task RemoveAccountAsync(int userId, string platform, CancellationToken ct = default);
    Task<IReadOnlyList<LinkedAccount>> VerifiedAccountsAsync(string platform, CancellationToken ct = default);

    // activities: false when (Kind, SourceKey) already exists
    Task<bool> TryAddActivityAsync(Activity activity, CancellationToken ct = default);
    Task<IReadOnlyList<Activity>> ActivitiesAsync(int userId, CancellationToken ct = default);
    Task<IReadOnlyList<DailyActivity>> DailyAsync(int userId, DateOnly from, DateOnly to, CancellationToken ct = default);
    Task<IReadOnlyList<(int UserId, int Points)>> PointsBetweenAsync(DateOnly from, DateOnly to, CancellationToken ct = default);

    // badges
    Task<IReadOnlyList<UserBadge>> BadgesAsync(int userId, CancellationToken ct = default);
    Task AddBadgeAsync(UserBadge badge, CancellationToken ct = default);
}

public sealed class ProgressOptions
{
    public const string Section = "Modules:Progress";

    public int PointsProblemSolved { get; set; } = 10;
    public int PointsCodeforcesAccepted { get; set; } = 10;
    public int PointsLessonCompleted { get; set; } = 5;
    public int PointsQuestCompleted { get; set; } = 5;
    public int PointsPerQuestStar { get; set; } = 2;
    public int PointsAnswerAccepted { get; set; } = 15;
    public int SyncIntervalMinutes { get; set; } = 30;
    public int HeatmapWeeks { get; set; } = 26;
    public int RankingSize { get; set; } = 10;
    /// <summary>Dev only: link and verify this handle for this user at startup (with Codeforces:UseFake).</summary>
    public int? SeedDemoUserId { get; set; }
}

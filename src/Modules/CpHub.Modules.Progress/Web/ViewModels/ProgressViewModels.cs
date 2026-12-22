namespace CpHub.Modules.Progress.Web.ViewModels;

/// <summary>Screen contract of /progress/accounts.</summary>
public sealed record LinkedAccountsPageVm(LinkedAccountsVm Accounts, ProgressTilesVm Tiles, HeatmapVm Heatmap, BadgesVm Badges,
    string? Message, bool IsError, bool OfflineDemo);

/// <summary>Widget LinkedAccounts (profile.side). <c>CanManage</c> is true on the owner's own page.</summary>
public sealed record LinkedAccountsVm(IReadOnlyList<LinkedAccountRowVm> Rows, bool CanManage);

/// <param name="State">Verified | Pending | NotLinked | Later</param>
public sealed record LinkedAccountRowVm(string Platform, string? Handle, string State, string? VerificationCode, string? LastSynced, string? ProfileUrl);

/// <summary>Widget ProgressTiles (profile.main): streak, longest streak, XP, problems solved.</summary>
public sealed record ProgressTilesVm(int CurrentStreak, int LongestStreak, int Xp, int Solved);

/// <summary>Widget Heatmap (profile.main): one cell per Tunis day, oldest first, intensity 0..4.</summary>
public sealed record HeatmapVm(int Weeks, int ActiveDays, IReadOnlyList<HeatmapCellVm> Cells);

public sealed record HeatmapCellVm(string Date, int Count, int Intensity);

/// <summary>Widget BadgeChips (profile.side): every badge, earned or not.</summary>
public sealed record BadgesVm(IReadOnlyList<BadgeVm> Badges);

public sealed record BadgeVm(string Code, string Name, string Description, bool Earned, string? EarnedOn);

/// <summary>Widget WeeklyRanking (community.side): points over the last 7 Tunis days.</summary>
public sealed record WeeklyRankingVm(IReadOnlyList<RankingRowVm> Rows);

public sealed record RankingRowVm(int Rank, int UserId, string Name, string Initials, int Points, bool IsMe);

/// <summary>What a Progress widget provider hands to its ViewComponent: whose progress to show.</summary>
public sealed record ProgressWidgetArgs(int UserId, bool IsOwner);

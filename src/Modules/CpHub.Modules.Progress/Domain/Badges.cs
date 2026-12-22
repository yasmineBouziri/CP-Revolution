namespace CpHub.Modules.Progress.Domain;

/// <summary>What a badge rule can look at.</summary>
internal sealed record ProgressSnapshot(int UserId, StreakInfo Streak, int Xp, IReadOnlyDictionary<string, int> CountByKind)
{
    public int Count(string kind) => CountByKind.GetValueOrDefault(kind);
    public int Solved => ActivityKinds.Solves.Sum(Count);
}

/// <summary>Strategy (spec 3.9): one small class per badge. Adding a badge = adding a class and registering it.</summary>
internal interface IBadgeRule
{
    string Code { get; }
    string Name { get; }
    string Description { get; }
    bool IsEarned(ProgressSnapshot snapshot);
}

internal sealed class FirstSolveBadge : IBadgeRule
{
    public string Code => "first-solve";
    public string Name => "First solve";
    public string Description => "Solved a first problem";
    public bool IsEarned(ProgressSnapshot s) => s.Solved >= 1;
}

internal sealed class SevenDayStreakBadge : IBadgeRule
{
    public string Code => "7-day-streak";
    public string Name => "7-day streak";
    public string Description => "Active seven days in a row";
    public bool IsEarned(ProgressSnapshot s) => s.Streak.Longest >= 7;
}

internal sealed class HundredProblemsBadge : IBadgeRule
{
    public string Code => "100-problems";
    public string Name => "100 problems";
    public string Description => "Solved one hundred problems";
    public bool IsEarned(ProgressSnapshot s) => s.Solved >= 100;
}

internal sealed class FirstContestBadge : IBadgeRule
{
    public string Code => "first-contest";
    public string Name => "First contest";
    public string Description => "Registered for a first contest or event";
    public bool IsEarned(ProgressSnapshot s) => s.Count(ActivityKinds.EventRegistration) >= 1;
}

internal sealed class HelperBadge : IBadgeRule
{
    public string Code => "helper";
    public string Name => "Helper";
    public string Description => "Had an answer accepted in the community";
    public bool IsEarned(ProgressSnapshot s) => s.Count(ActivityKinds.AnswerAccepted) >= 1;
}

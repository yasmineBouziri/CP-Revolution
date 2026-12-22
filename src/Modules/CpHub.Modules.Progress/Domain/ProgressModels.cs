namespace CpHub.Modules.Progress.Domain;

/// <summary>A handle on an outside platform (prg_linked_accounts). Unique per (Platform, Handle).</summary>
internal sealed class LinkedAccount
{
    public required int Id { get; init; }
    public required int UserId { get; init; }
    public required string Platform { get; init; }
    public required string Handle { get; init; }
    public required string VerificationCode { get; init; }
    public bool IsVerified { get; set; }
    public DateTime? LastSyncedAt { get; set; }
}

/// <summary>One thing a user did (prg_activities). (Kind, SourceKey) is unique, which makes recording idempotent.</summary>
internal sealed record Activity(int UserId, string Kind, string SourceKey, int Points, DateTime OccurredAtUtc, DateOnly TunisDate);

/// <summary>Activities aggregated per Tunis day (prg_daily_activity).</summary>
internal sealed record DailyActivity(int UserId, DateOnly Date, int Count, int Points);

internal sealed record StreakInfo(int Current, int Longest, DateOnly? LastActiveDate);

internal sealed record UserBadge(int UserId, string Code, DateTime EarnedAtUtc);

internal static class Platforms
{
    public const string Codeforces = "Codeforces";
}

/// <summary>Activity kinds. Kinds in <see cref="NotForStreak"/> are recorded (for badges) but never move the streak.</summary>
internal static class ActivityKinds
{
    public const string ProblemSolved = "problem-solved";
    public const string CodeforcesAccepted = "cf-accepted";
    public const string LessonCompleted = "lesson-completed";
    public const string QuestCompleted = "quest-completed";
    public const string AnswerAccepted = "answer-accepted";
    public const string EventRegistration = "event-registration";

    public static readonly IReadOnlySet<string> Solves = new HashSet<string> { ProblemSolved, CodeforcesAccepted };
    public static readonly IReadOnlySet<string> NotForStreak = new HashSet<string> { EventRegistration };
}

/// <summary>Streak rules (spec 8.4), as a pure function so it is easy to test and to repair drift.</summary>
internal static class StreakCalculator
{
    /// <summary>
    /// Current = consecutive active days ending today, or ending yesterday (today is not over yet).
    /// Longest = the longest run ever.
    /// </summary>
    public static StreakInfo Compute(IEnumerable<DateOnly> activeDays, DateOnly today)
    {
        var days = activeDays.Where(d => d <= today).Distinct().Order().ToList();
        if (days.Count == 0)
            return new StreakInfo(0, 0, null);

        int longest = 1, run = 1;
        for (var i = 1; i < days.Count; i++)
        {
            run = days[i].DayNumber - days[i - 1].DayNumber == 1 ? run + 1 : 1;
            longest = Math.Max(longest, run);
        }

        var last = days[^1];
        var current = today.DayNumber - last.DayNumber <= 1 ? run : 0;
        return new StreakInfo(current, longest, last);
    }
}

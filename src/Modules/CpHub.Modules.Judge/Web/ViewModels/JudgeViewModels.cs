using System.Globalization;
using CpHub.Contracts;

namespace CpHub.Modules.Judge.Web.ViewModels;

/// <summary>Small helpers shared by the Judge view models (difficulty 1-5 to theme level, limits text).</summary>
internal static class JudgeDisplay
{
    public static LevelKey Level(int difficulty) => (LevelKey)Math.Clamp(difficulty, 1, 4);
    public static int Stage(int difficulty) => difficulty >= 5 ? 2 : 1;

    public static string Limits(int timeLimitMs, int memoryLimitMb)
        => $"{(timeLimitMs / 1000.0).ToString("0.#", CultureInfo.InvariantCulture)} s \u00b7 {memoryLimitMb} MB";
}

/// <summary>
/// Screen contract for /practice (problem catalog).
/// </summary>
public sealed record PracticeListVm(
    string? Query,
    int? Difficulty,
    bool IsSimulatedRunner,
    IReadOnlyList<PracticeProblemRowVm> Problems);

public sealed record PracticeProblemRowVm(
    int Id,
    string Slug,
    string Title,
    string TopicName,
    int Difficulty,
    int TimeLimitMs,
    int MemoryLimitMb,
    bool IsSolved)
{
    public LevelKey Level => JudgeDisplay.Level(Difficulty);
    public int Stage => JudgeDisplay.Stage(Difficulty);
    public string LimitsText => JudgeDisplay.Limits(TimeLimitMs, MemoryLimitMb);
}

/// <summary>
/// Screen contract for /practice/{slug} (spec section 4.5 Figure 4.2 &amp; section 4.7).
/// </summary>
public sealed record ProblemPageVm(
    int Id,
    string Slug,
    string Title,
    string TopicName,
    int Difficulty,
    int TimeLimitMs,
    int MemoryLimitMb,
    string Statement,
    string ExampleInput,
    string ExampleOutput,
    IReadOnlyList<string> Hints,
    string ActiveTab,
    string SourceCode,
    string CustomInput,
    bool IsSolved,
    bool IsSimulatedRunner,
    RunResult? LastRun,
    SubmissionResult? ActiveSubmission,
    string? CompileLog,
    IReadOnlyList<SubmissionHistoryRowVm> Submissions,
    string? ActiveSummary = null)
{
    public LevelKey Level => JudgeDisplay.Level(Difficulty);
    public int Stage => JudgeDisplay.Stage(Difficulty);
    public string LimitsText => JudgeDisplay.Limits(TimeLimitMs, MemoryLimitMb);
}

public sealed record SubmissionHistoryRowVm(
    int Id,
    Verdict Verdict,
    int TimeMs,
    int TestsPassed,
    int TestsTotal,
    DateTime SubmittedAtUtc);

/// <summary>
/// Screen contract for /submissions (spec section 6.2).
/// </summary>
public sealed record SubmissionsPageVm(
    IReadOnlyList<UserSubmissionItemVm> Submissions);

public sealed record UserSubmissionItemVm(
    int Id,
    string ProblemSlug,
    string ProblemTitle,
    Verdict Verdict,
    int TimeMs,
    int TestsPassed,
    int TestsTotal,
    DateTime SubmittedAtUtc);

/// <summary>
/// Reusable ViewComponent contract for JudgePanel (spec section 4.6 &amp; 6.2).
/// </summary>
public sealed record JudgePanelVm(
    int ProblemId,
    string ProblemSlug,
    string ProblemTitle,
    int TimeLimitMs,
    int MemoryLimitMb,
    string StarterCode,
    bool IsSimulatedRunner)
{
    public string LimitsText => JudgeDisplay.Limits(TimeLimitMs, MemoryLimitMb);
}

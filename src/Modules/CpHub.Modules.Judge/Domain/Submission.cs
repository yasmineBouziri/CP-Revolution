using CpHub.Contracts;
using CpHub.SharedKernel;

namespace CpHub.Modules.Judge.Domain;

/// <summary>
/// Maps to jdg_submissions (spec section 7.4).
/// </summary>
internal sealed class Submission : Entity
{
    public int UserId { get; private set; }
    public int ProblemId { get; private set; }
    public Verdict Verdict { get; private set; } = Verdict.Pending;
    public int TimeMs { get; private set; }
    public int MemoryKb { get; private set; }
    public int TestsPassed { get; private set; }
    public int TestsTotal { get; private set; }
    public string DetailId { get; private set; } = string.Empty;
    public DateTime SubmittedAt { get; private set; }

    private Submission() { }

    public Submission(
        int id,
        int userId,
        int problemId,
        int testsTotal,
        DateTime utcNow)
    {
        Id = id;
        UserId = userId;
        ProblemId = problemId;
        TestsTotal = testsTotal;
        Verdict = Verdict.Pending;
        SubmittedAt = utcNow;
        CreatedAt = utcNow;
        UpdatedAt = utcNow;
    }

    public void Complete(
        Verdict verdict,
        int timeMs,
        int memoryKb,
        int testsPassed,
        int testsTotal,
        string detailId,
        DateTime utcNow)
    {
        if (Verdict != Verdict.Pending)
            throw new InvalidOperationException($"Submission {Id} is already completed with verdict {Verdict}.");

        Verdict = verdict;
        TimeMs = timeMs;
        MemoryKb = memoryKb;
        TestsPassed = testsPassed;
        TestsTotal = testsTotal;
        DetailId = detailId;
        UpdatedAt = utcNow;
    }
}

/// <summary>
/// Maps to jdg_solved (spec section 7.4).
/// </summary>
internal sealed record SolvedProblem(int UserId, int ProblemId, DateTime FirstSolvedAt);

/// <summary>
/// Maps to MongoDB collection judge_tests (spec section 3.6 & 7.9).
/// </summary>
internal sealed record JudgeTestCase(string Name, string Input, string ExpectedOutput, bool Hidden);

internal sealed record JudgeTestSet(
    int ProblemId,
    IReadOnlyList<JudgeTestCase> Tests,
    string? HarnessWrapper = null,
    IReadOnlyList<string>? ExpectedEvents = null);

/// <summary>
/// Maps to MongoDB collection judge_submission_details (spec section 3.6).
/// </summary>
internal sealed record SubmissionTestDetail(string Name, Verdict Verdict, int TimeMs, bool Hidden);

internal sealed record SubmissionDetail(
    string Id,
    string SourceCode,
    string Language,
    string? CompileLog,
    IReadOnlyList<SubmissionTestDetail> Tests,
    IReadOnlyList<string> Events);

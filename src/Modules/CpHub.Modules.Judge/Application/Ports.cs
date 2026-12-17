using CpHub.Contracts;
using CpHub.Modules.Judge.Domain;
using CpHub.SharedKernel;

namespace CpHub.Modules.Judge.Application;

/// <summary>
/// Execution engine port hidden behind IJudgeRunner (spec section 6.2 & Appendix B).
/// </summary>
internal interface IJudgeRunner
{
    Task<RunResult> CompileAndRunAsync(RunRequest request, CancellationToken ct = default);
}

/// <summary>
/// Tells the UI whether submissions run on real g++ or on the simulated runner.
/// </summary>
internal interface IJudgeRunnerStatus
{
    bool IsSimulated { get; }
}

/// <summary>
/// Strategy port for comparing program stdout against expected output (spec section 3.9 & 6.2).
/// </summary>
internal interface IOutputChecker
{
    bool Compare(string? actual, string? expected);
}

/// <summary>
/// Basic guard scanning C++ source for forbidden APIs (system, fork, network, file I/O).
/// </summary>
internal interface IForbiddenApiScanner
{
    Result Scan(string sourceCode);
}

/// <summary>
/// Relational persistence port for jdg_problems, jdg_submissions, jdg_solved (spec section 7.4).
/// </summary>
internal interface IJudgeRepository
{
    Task<IReadOnlyList<Problem>> GetPublishedProblemsAsync(string? query, int? difficulty, int max, CancellationToken ct = default);
    Task<Problem?> GetProblemByIdAsync(int problemId, CancellationToken ct = default);
    Task<Problem?> GetProblemBySlugAsync(string slug, CancellationToken ct = default);

    Task<Submission> CreatePendingSubmissionAsync(int userId, int problemId, int testsTotal, DateTime utcNow, CancellationToken ct = default);
    Task SaveSubmissionAsync(Submission submission, CancellationToken ct = default);
    Task<Submission?> GetSubmissionAsync(int submissionId, CancellationToken ct = default);
    Task<IReadOnlyList<Submission>> GetUserSubmissionsAsync(int userId, int? problemId, int max, CancellationToken ct = default);

    Task<bool> TryMarkSolvedAsync(int userId, int problemId, DateTime utcNow, CancellationToken ct = default);
    Task<IReadOnlySet<int>> GetSolvedProblemIdsAsync(int userId, CancellationToken ct = default);
}

/// <summary>
/// Document store port for judge_tests and judge_submission_details (spec section 3.6 & 7.4).
/// </summary>
internal interface IJudgeDocumentStore
{
    Task<JudgeTestSet?> GetTestSetAsync(int problemId, CancellationToken ct = default);
    Task SaveTestSetAsync(JudgeTestSet testSet, CancellationToken ct = default);

    Task<string> SaveSubmissionDetailAsync(SubmissionDetail detail, CancellationToken ct = default);
    Task<SubmissionDetail?> GetSubmissionDetailAsync(string detailId, CancellationToken ct = default);
}

/// <summary>
/// Bounded submission queue port (spec section 8.3).
/// </summary>
internal interface ISubmissionQueue
{
    int PendingCount { get; }
    Task<SubmissionResult> EnqueueAndWaitAsync(SubmissionWorkItem item, CancellationToken ct = default);
}

internal sealed record SubmissionWorkItem(
    Submission Submission,
    Problem Problem,
    JudgeTestSet TestSet,
    string SourceCode,
    string Language);

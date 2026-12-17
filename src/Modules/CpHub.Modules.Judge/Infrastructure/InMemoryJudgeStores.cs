using System.Collections.Concurrent;
using CpHub.Modules.Judge.Application;
using CpHub.Modules.Judge.Domain;

namespace CpHub.Modules.Judge.Infrastructure;

/// <summary>
/// In-memory relational store for jdg_problems, jdg_submissions, jdg_solved (until EF Core MySQL DbContext is wired).
/// </summary>
internal sealed class InMemoryJudgeRepository : IJudgeRepository
{
    private readonly List<Problem> _problems;
    private readonly ConcurrentDictionary<int, Submission> _submissions = new();
    private readonly ConcurrentDictionary<(int UserId, int ProblemId), SolvedProblem> _solved = new();
    private int _nextSubmissionId;

    public InMemoryJudgeRepository(IEnumerable<Problem> seededProblems)
    {
        _problems = [.. seededProblems];
    }

    public Task<IReadOnlyList<Problem>> GetPublishedProblemsAsync(
        string? query, int? difficulty, int max, CancellationToken ct = default)
    {
        IEnumerable<Problem> q = _problems.Where(p => p.IsPublished && p.Kind == ProblemKind.Standard);

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = q.Where(p =>
                p.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                p.Slug.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                p.TopicName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                p.Statement.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        if (difficulty is >= 1 and <= 5)
            q = q.Where(p => p.Difficulty == difficulty.Value);

        return Task.FromResult<IReadOnlyList<Problem>>(q.Take(Math.Max(1, max)).ToList());
    }

    public Task<Problem?> GetProblemByIdAsync(int problemId, CancellationToken ct = default)
        => Task.FromResult(_problems.FirstOrDefault(p => p.Id == problemId));

    public Task<Problem?> GetProblemBySlugAsync(string slug, CancellationToken ct = default)
    {
        var normalized = slug.Trim().ToLowerInvariant();
        return Task.FromResult(_problems.FirstOrDefault(p => p.Slug == normalized));
    }

    public Task<Submission> CreatePendingSubmissionAsync(
        int userId, int problemId, int testsTotal, DateTime utcNow, CancellationToken ct = default)
    {
        var id = Interlocked.Increment(ref _nextSubmissionId);
        var submission = new Submission(id, userId, problemId, testsTotal, utcNow);
        _submissions[id] = submission;
        return Task.FromResult(submission);
    }

    public Task SaveSubmissionAsync(Submission submission, CancellationToken ct = default)
    {
        _submissions[submission.Id] = submission;
        return Task.CompletedTask;
    }

    public Task<Submission?> GetSubmissionAsync(int submissionId, CancellationToken ct = default)
    {
        _submissions.TryGetValue(submissionId, out var submission);
        return Task.FromResult(submission);
    }

    public Task<IReadOnlyList<Submission>> GetUserSubmissionsAsync(
        int userId, int? problemId, int max, CancellationToken ct = default)
    {
        var list = _submissions.Values
            .Where(s => s.UserId == userId && (!problemId.HasValue || s.ProblemId == problemId.Value))
            .OrderByDescending(s => s.SubmittedAt)
            .ThenByDescending(s => s.Id)
            .Take(Math.Max(1, max))
            .ToList();
        return Task.FromResult<IReadOnlyList<Submission>>(list);
    }

    public Task<bool> TryMarkSolvedAsync(int userId, int problemId, DateTime utcNow, CancellationToken ct = default)
    {
        var added = _solved.TryAdd((userId, problemId), new SolvedProblem(userId, problemId, utcNow));
        return Task.FromResult(added);
    }

    public Task<IReadOnlySet<int>> GetSolvedProblemIdsAsync(int userId, CancellationToken ct = default)
    {
        var ids = _solved.Keys
            .Where(k => k.UserId == userId)
            .Select(k => k.ProblemId)
            .ToHashSet();
        return Task.FromResult<IReadOnlySet<int>>(ids);
    }
}

/// <summary>
/// In-memory document store for judge_tests and judge_submission_details (spec section 3.6).
/// </summary>
internal sealed class InMemoryJudgeDocumentStore : IJudgeDocumentStore
{
    private readonly ConcurrentDictionary<int, JudgeTestSet> _testSets = new();
    private readonly ConcurrentDictionary<string, SubmissionDetail> _details = new();

    public InMemoryJudgeDocumentStore(IEnumerable<JudgeTestSet> seededTests)
    {
        foreach (var set in seededTests)
            _testSets[set.ProblemId] = set;
    }

    public Task<JudgeTestSet?> GetTestSetAsync(int problemId, CancellationToken ct = default)
    {
        _testSets.TryGetValue(problemId, out var set);
        return Task.FromResult(set);
    }

    public Task SaveTestSetAsync(JudgeTestSet testSet, CancellationToken ct = default)
    {
        _testSets[testSet.ProblemId] = testSet;
        return Task.CompletedTask;
    }

    public Task<string> SaveSubmissionDetailAsync(SubmissionDetail detail, CancellationToken ct = default)
    {
        var id = string.IsNullOrEmpty(detail.Id) ? Guid.NewGuid().ToString("N")[..24] : detail.Id;
        _details[id] = detail with { Id = id };
        return Task.FromResult(id);
    }

    public Task<SubmissionDetail?> GetSubmissionDetailAsync(string detailId, CancellationToken ct = default)
    {
        _details.TryGetValue(detailId, out var detail);
        return Task.FromResult(detail);
    }
}

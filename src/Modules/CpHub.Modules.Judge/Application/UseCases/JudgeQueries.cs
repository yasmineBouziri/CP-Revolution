using CpHub.Contracts;
using CpHub.Modules.Judge.Domain;
using CpHub.Modules.Judge.Web.ViewModels;
using CpHub.SharedKernel;

namespace CpHub.Modules.Judge.Application.UseCases;

internal sealed record GetPracticeListQuery(string? Query, int? Difficulty, int? UserId, bool IsSimulatedRunner);

internal sealed class GetPracticeListHandler(IJudgeRepository repository)
{
    public async Task<PracticeListVm> HandleAsync(GetPracticeListQuery query, CancellationToken ct = default)
    {
        var problems = await repository.GetPublishedProblemsAsync(query.Query, query.Difficulty, 100, ct);
        var solvedIds = query.UserId is int uid
            ? await repository.GetSolvedProblemIdsAsync(uid, ct)
            : new HashSet<int>();

        var rows = problems.Select(p => new PracticeProblemRowVm(
            p.Id,
            p.Slug,
            p.Title,
            p.TopicName,
            p.Difficulty,
            p.TimeLimitMs,
            p.MemoryLimitMb,
            solvedIds.Contains(p.Id))).ToList();

        return new PracticeListVm(query.Query, query.Difficulty, query.IsSimulatedRunner, rows);
    }
}

internal sealed record GetProblemPageQuery(
    string Slug,
    int? UserId,
    bool IsSimulatedRunner,
    string? Tab = null,
    int? SubmissionId = null,
    string? SourceCode = null,
    string? CustomInput = null,
    RunResult? LastRun = null);

internal sealed class GetProblemPageHandler(
    IJudgeRepository repository,
    IJudgeDocumentStore documents)
{
    public async Task<Result<ProblemPageVm>> HandleAsync(GetProblemPageQuery query, CancellationToken ct = default)
    {
        var problem = await repository.GetProblemBySlugAsync(query.Slug, ct);
        if (problem is null || !problem.IsPublished)
            return Result.Failure<ProblemPageVm>(new Error("Judge.ProblemNotFound", $"Problem '{query.Slug}' not found."));

        var submissions = query.UserId is int uid
            ? await repository.GetUserSubmissionsAsync(uid, problem.Id, 20, ct)
            : Array.Empty<Submission>();

        var solvedIds = query.UserId is int id
            ? await repository.GetSolvedProblemIdsAsync(id, ct)
            : new HashSet<int>();

        Submission? activeSub = null;
        if (query.SubmissionId is int sid)
        {
            var candidate = await repository.GetSubmissionAsync(sid, ct);
            if (candidate is not null && candidate.ProblemId == problem.Id)
                activeSub = candidate;
        }
        else if (submissions.Count > 0)
        {
            activeSub = submissions[0];
        }

        SubmissionDetail? detail = null;
        if (activeSub is not null && !string.IsNullOrEmpty(activeSub.DetailId))
            detail = await documents.GetSubmissionDetailAsync(activeSub.DetailId, ct);

        var activeResult = activeSub is null
            ? null
            : SubmissionMapper.ToResult(activeSub, detail);

        var activeTab = query.Tab?.ToLowerInvariant() switch
        {
            "hints" => "hints",
            "discussion" => "discussion",
            "submissions" => "submissions",
            _ => "statement"
        };

        var sourceCode = query.SourceCode
            ?? detail?.SourceCode
            ?? CppTemplates.EmptyCpp17;

        var customInput = query.CustomInput ?? problem.ExampleInput;

        var vm = new ProblemPageVm(
            problem.Id,
            problem.Slug,
            problem.Title,
            problem.TopicName,
            problem.Difficulty,
            problem.TimeLimitMs,
            problem.MemoryLimitMb,
            problem.Statement,
            problem.ExampleInput,
            problem.ExampleOutput,
            problem.Hints,
            activeTab,
            sourceCode,
            customInput,
            solvedIds.Contains(problem.Id),
            query.IsSimulatedRunner,
            query.LastRun,
            activeResult,
            detail?.CompileLog,
            submissions.Select(s => new SubmissionHistoryRowVm(
                s.Id, s.Verdict, s.TimeMs, s.TestsPassed, s.TestsTotal, s.SubmittedAt)).ToList(),
            activeResult is null ? null : VerdictSummary.For(activeResult));

        return Result.Success(vm);
    }
}

internal sealed record GetSubmissionsQuery(int UserId);

internal sealed class GetSubmissionsHandler(IJudgeRepository repository)
{
    public async Task<SubmissionsPageVm> HandleAsync(GetSubmissionsQuery query, CancellationToken ct = default)
    {
        var submissions = await repository.GetUserSubmissionsAsync(query.UserId, null, 50, ct);
        var problems = await repository.GetPublishedProblemsAsync(null, null, 500, ct);
        var problemById = problems.ToDictionary(p => p.Id);

        var items = submissions
            .Select(s =>
            {
                problemById.TryGetValue(s.ProblemId, out var prob);
                return new UserSubmissionItemVm(
                    s.Id,
                    prob?.Slug ?? s.ProblemId.ToString(),
                    prob?.Title ?? $"Problem #{s.ProblemId}",
                    s.Verdict,
                    s.TimeMs,
                    s.TestsPassed,
                    s.TestsTotal,
                    s.SubmittedAt);
            })
            .ToList();

        return new SubmissionsPageVm(items);
    }
}

using CpHub.Contracts;
using CpHub.Modules.Judge.Application;
using CpHub.Modules.Judge.Application.UseCases;
using CpHub.Modules.Judge.Domain;
using CpHub.Modules.Judge.Web.ViewModels;
using CpHub.SharedKernel;

namespace CpHub.Modules.Judge.Web;

/// <summary>Internal implementation of <see cref="IJudgePages"/>: it only forwards to the right handler.</summary>
internal sealed class JudgePages(
    GetPracticeListHandler listHandler,
    GetProblemPageHandler pageHandler,
    GetSubmissionsHandler submissionsHandler,
    RunCodeHandler runHandler,
    SubmitCodeHandler submitHandler,
    IJudgeRepository repository,
    IJudgeRunnerStatus runner) : IJudgePages
{
    public Task<PracticeListVm> ListAsync(string? query, int? difficulty, int? userId, CancellationToken ct = default)
        => listHandler.HandleAsync(new GetPracticeListQuery(query, difficulty, userId, runner.IsSimulated), ct);

    public Task<Result<ProblemPageVm>> ProblemAsync(string slug, int? userId, string? tab, int? submissionId, CancellationToken ct = default)
        => pageHandler.HandleAsync(new GetProblemPageQuery(slug, userId, runner.IsSimulated, tab, submissionId), ct);

    public Task<Result<ProblemPageVm>> ProblemAfterRunAsync(
        string slug, int? userId, string sourceCode, string customInput, RunResult lastRun, CancellationToken ct = default)
        => pageHandler.HandleAsync(
            new GetProblemPageQuery(slug, userId, runner.IsSimulated,
                SourceCode: sourceCode, CustomInput: customInput, LastRun: lastRun), ct);

    public Task<SubmissionsPageVm> SubmissionsAsync(int userId, CancellationToken ct = default)
        => submissionsHandler.HandleAsync(new GetSubmissionsQuery(userId), ct);

    public async Task<RunResult?> RunAsync(string slug, string sourceCode, string customInput, CancellationToken ct = default)
    {
        var problem = await repository.GetProblemBySlugAsync(slug, ct);
        if (problem is null || !problem.IsPublished)
            return null;

        var result = await runHandler.HandleAsync(new RunCodeCommand(sourceCode, customInput, problem.TimeLimitMs), ct);
        return result.IsSuccess
            ? result.Value!
            : new RunResult(Verdict.CompilationError, string.Empty, result.Error.Message, 0);
    }

    public async Task<Result<int>> SubmitAsync(string slug, int userId, string sourceCode, CancellationToken ct = default)
    {
        var problem = await repository.GetProblemBySlugAsync(slug, ct);
        if (problem is null || !problem.IsPublished)
            return Result.Failure<int>(new Error("Judge.ProblemNotFound", $"Problem '{slug}' was not found."));

        var result = await submitHandler.HandleAsync(new SubmitCodeCommand(userId, problem.Id, sourceCode), ct);
        return result.IsSuccess
            ? Result.Success(result.Value!.SubmissionId)
            : Result.Failure<int>(result.Error);
    }

    public async Task<JudgePanelVm?> PanelAsync(int problemId, CancellationToken ct = default)
    {
        var problem = await repository.GetProblemByIdAsync(problemId, ct);
        return problem is null
            ? null
            : new JudgePanelVm(
                problem.Id, problem.Slug, problem.Title,
                problem.TimeLimitMs, problem.MemoryLimitMb,
                CppTemplates.EmptyCpp17, runner.IsSimulated);
    }
}

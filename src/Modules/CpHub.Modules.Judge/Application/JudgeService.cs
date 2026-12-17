using CpHub.Contracts;
using CpHub.Modules.Judge.Application.UseCases;

namespace CpHub.Modules.Judge.Application;

/// <summary>
/// What other modules see: the public <see cref="IJudgeService"/> contract.
/// It only translates between the contract's DTOs and our own commands/handlers.
/// </summary>
internal sealed class JudgeService(
    RunCodeHandler runHandler,
    SubmitCodeHandler submitHandler,
    IJudgeRepository repository,
    IJudgeDocumentStore documents) : IJudgeService
{
    public async Task<RunResult> RunAsync(RunRequest request, CancellationToken ct = default)
    {
        var result = await runHandler.HandleAsync(
            new RunCodeCommand(request.SourceCode, request.Input, request.TimeLimitMs, request.Language),
            ct);

        return result.IsSuccess
            ? result.Value!
            : new RunResult(Verdict.CompilationError, string.Empty, result.Error.Message, 0);
    }

    public async Task<SubmissionResult> SubmitAsync(SubmitRequest request, CancellationToken ct = default)
    {
        var result = await submitHandler.HandleAsync(
            new SubmitCodeCommand(request.UserId, request.ProblemId, request.SourceCode, request.Language),
            ct);

        if (result.IsFailure)
            throw new InvalidOperationException(result.Error.Message);

        return result.Value!;
    }

    public async Task<SubmissionResult?> GetResultAsync(int submissionId, CancellationToken ct = default)
    {
        var submission = await repository.GetSubmissionAsync(submissionId, ct);
        if (submission is null)
            return null;

        var detail = string.IsNullOrEmpty(submission.DetailId)
            ? null
            : await documents.GetSubmissionDetailAsync(submission.DetailId, ct);

        return SubmissionMapper.ToResult(submission, detail);
    }
}

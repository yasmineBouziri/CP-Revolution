using CpHub.Contracts;
using CpHub.Modules.Judge.Domain;
using CpHub.SharedKernel;

namespace CpHub.Modules.Judge.Application.UseCases;

internal sealed record RunCodeCommand(string SourceCode, string Input, int TimeLimitMs, string Language = "cpp");

internal sealed class RunCodeHandler(
    IJudgeRunner runner,
    IForbiddenApiScanner scanner)
{
    public async Task<Result<RunResult>> HandleAsync(RunCodeCommand command, CancellationToken ct = default)
    {
        if (!string.Equals(command.Language, "cpp", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<RunResult>(
                new Error("Judge.UnsupportedLanguage", $"Unsupported language '{command.Language}'. Only C++ is supported."));
        }

        var scan = scanner.Scan(command.SourceCode);
        if (scan.IsFailure)
            return Result.Success(new RunResult(Verdict.CompilationError, string.Empty, scan.Error.Message, 0));

        var result = await runner.CompileAndRunAsync(
            new RunRequest(command.SourceCode, command.Input, command.TimeLimitMs, command.Language),
            ct);

        return Result.Success(result);
    }
}

internal sealed record SubmitCodeCommand(int UserId, int ProblemId, string SourceCode, string Language = "cpp");

internal sealed class SubmitCodeHandler(
    IJudgeRepository repository,
    IJudgeDocumentStore documents,
    ISubmissionQueue queue,
    IClock clock)
{
    public async Task<Result<SubmissionResult>> HandleAsync(SubmitCodeCommand command, CancellationToken ct = default)
    {
        if (!string.Equals(command.Language, "cpp", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<SubmissionResult>(
                new Error("Judge.UnsupportedLanguage", $"Unsupported language '{command.Language}'. Only C++ is supported."));
        }

        var problem = await repository.GetProblemByIdAsync(command.ProblemId, ct);
        if (problem is null)
            return Result.Failure<SubmissionResult>(new Error("Judge.ProblemNotFound", $"Problem {command.ProblemId} was not found."));

        var testSet = await documents.GetTestSetAsync(problem.Id, ct)
            ?? new JudgeTestSet(problem.Id, []);

        var submission = await repository.CreatePendingSubmissionAsync(
            command.UserId,
            problem.Id,
            testSet.Tests.Count,
            clock.UtcNow,
            ct);

        var result = await queue.EnqueueAndWaitAsync(
            new SubmissionWorkItem(submission, problem, testSet, command.SourceCode, command.Language),
            ct);

        return Result.Success(result);
    }
}

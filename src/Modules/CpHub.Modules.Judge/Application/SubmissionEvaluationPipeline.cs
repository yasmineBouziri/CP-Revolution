using CpHub.Contracts;
using CpHub.Modules.Judge.Domain;
using CpHub.SharedKernel;

namespace CpHub.Modules.Judge.Application;

/// <summary>
/// Pipeline (spec 8.3): forbidden-API scan -> compile & run each test -> token check -> verdict -> store -> publish ProblemSolved.
/// </summary>
internal sealed class SubmissionEvaluationPipeline(
    IJudgeRunner runner,
    IOutputChecker checker,
    IForbiddenApiScanner scanner,
    IJudgeRepository repository,
    IJudgeDocumentStore documents,
    IClock clock,
    IEventBus eventBus)
{
    public async Task<SubmissionResult> ExecuteAsync(SubmissionWorkItem item, CancellationToken ct = default)
    {
        var submission = item.Submission;
        var problem = item.Problem;
        var tests = item.TestSet.Tests;

        var scanResult = scanner.Scan(item.SourceCode);
        if (scanResult.IsFailure)
        {
            var blockedDetails = tests
                .Select(t => new SubmissionTestDetail(t.Name, Verdict.CompilationError, 0, t.Hidden))
                .ToList();

            var detailId = await documents.SaveSubmissionDetailAsync(
                new SubmissionDetail(string.Empty, item.SourceCode, item.Language, scanResult.Error.Message, blockedDetails, []),
                ct);

            submission.Complete(Verdict.CompilationError, 0, 0, 0, tests.Count, detailId, clock.UtcNow);
            await repository.SaveSubmissionAsync(submission, ct);
            return ToResult(submission, blockedDetails, []);
        }

        var effectiveCode = problem.Kind == ProblemKind.KidsHarness && !string.IsNullOrWhiteSpace(item.TestSet.HarnessWrapper)
            ? item.TestSet.HarnessWrapper.Replace("{{USER_CODE}}", item.SourceCode, StringComparison.Ordinal)
            : item.SourceCode;

        var testDetails = new List<SubmissionTestDetail>(tests.Count);
        var events = new List<string>();
        var maxTimeMs = 0;
        var passed = 0;
        var overall = Verdict.Accepted;
        string? compileLog = null;
        var abortedOnFailure = false;

        foreach (var test in tests)
        {
            if (abortedOnFailure)
            {
                testDetails.Add(new SubmissionTestDetail(test.Name, Verdict.Pending, 0, test.Hidden));
                continue;
            }

            var run = await runner.CompileAndRunAsync(
                new RunRequest(effectiveCode, test.Input, problem.TimeLimitMs, item.Language),
                ct);

            compileLog ??= run.CompileLog;
            maxTimeMs = Math.Max(maxTimeMs, run.TimeMs);

            if (run.Verdict == Verdict.CompilationError)
            {
                overall = Verdict.CompilationError;
                abortedOnFailure = true;
                testDetails.Add(new SubmissionTestDetail(test.Name, Verdict.CompilationError, 0, test.Hidden));
                continue;
            }

            if (problem.Kind == ProblemKind.KidsHarness)
                events.AddRange(ExtractHarnessEvents(run.Output));

            var caseVerdict = run.Verdict;
            if (caseVerdict == Verdict.Accepted)
            {
                caseVerdict = checker.Compare(run.Output, test.ExpectedOutput)
                    ? Verdict.Accepted
                    : Verdict.WrongAnswer;
            }

            if (caseVerdict == Verdict.Accepted)
            {
                passed++;
            }
            else
            {
                overall = caseVerdict;
                abortedOnFailure = true;
            }

            testDetails.Add(new SubmissionTestDetail(test.Name, caseVerdict, run.TimeMs, test.Hidden));
        }

        var savedDetailId = await documents.SaveSubmissionDetailAsync(
            new SubmissionDetail(string.Empty, item.SourceCode, item.Language, compileLog, testDetails, events),
            ct);

        submission.Complete(overall, maxTimeMs, 0, passed, tests.Count, savedDetailId, clock.UtcNow);
        await repository.SaveSubmissionAsync(submission, ct);

        if (overall == Verdict.Accepted)
        {
            var firstTimeSolved = await repository.TryMarkSolvedAsync(submission.UserId, problem.Id, clock.UtcNow, ct);
            if (firstTimeSolved)
                await eventBus.PublishAsync(new ProblemSolved(submission.UserId, problem.Id), ct);
        }

        return ToResult(submission, testDetails, events);
    }

    private static IEnumerable<string> ExtractHarnessEvents(string stdout)
    {
        if (string.IsNullOrWhiteSpace(stdout))
            return [];

        return stdout
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Where(line => line.StartsWith("EVENT:", StringComparison.Ordinal))
            .Select(line => line["EVENT:".Length..].Trim());
    }

    private static SubmissionResult ToResult(
        Submission submission,
        IReadOnlyList<SubmissionTestDetail> details,
        IReadOnlyList<string> events)
    {
        return new SubmissionResult(
            submission.Id,
            submission.Verdict,
            submission.TimeMs,
            submission.TestsPassed,
            submission.TestsTotal,
            details.Select(d => new TestResult(d.Name, d.Verdict, d.TimeMs, d.Hidden)).ToList(),
            events);
    }
}

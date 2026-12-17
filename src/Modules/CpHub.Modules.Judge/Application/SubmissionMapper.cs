using CpHub.Contracts;
using CpHub.Modules.Judge.Domain;

namespace CpHub.Modules.Judge.Application;

/// <summary>Turns a stored submission (+ its Mongo-style detail) into the public SubmissionResult DTO.</summary>
internal static class SubmissionMapper
{
    public static SubmissionResult ToResult(Submission submission, SubmissionDetail? detail) => new(
        submission.Id,
        submission.Verdict,
        submission.TimeMs,
        submission.TestsPassed,
        submission.TestsTotal,
        detail?.Tests.Select(t => new TestResult(t.Name, t.Verdict, t.TimeMs, t.Hidden)).ToList() ?? [],
        detail?.Events ?? []);
}

using CpHub.Contracts;

namespace CpHub.Modules.Judge.Application;

/// <summary>Human sentence for a submission, for example "Wrong answer on test 3".</summary>
internal static class VerdictSummary
{
    public static string For(SubmissionResult sub)
    {
        if (sub.Verdict == Verdict.Accepted)
            return $"Accepted ({sub.TestsPassed}/{sub.TestsTotal} tests)";
        if (sub.Verdict == Verdict.CompilationError)
            return "Compilation error";

        var prefix = sub.Verdict switch
        {
            Verdict.WrongAnswer => "Wrong answer",
            Verdict.TimeLimit => "Time limit exceeded",
            Verdict.RuntimeError => "Runtime error",
            _ => sub.Verdict.ToString()
        };

        for (var i = 0; i < sub.Tests.Count; i++)
        {
            var v = sub.Tests[i].Verdict;
            if (v != Verdict.Accepted && v != Verdict.Pending)
                return $"{prefix} on test {i + 1}";
        }
        return prefix;
    }
}

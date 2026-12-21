using System.Text.RegularExpressions;
using CpHub.Contracts;
using CpHub.Modules.KidsAdventure.Application;
using CpHub.Modules.KidsAdventure.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace CpHub.Modules.KidsAdventure.Infrastructure;

/// <summary>
/// Evaluates Kids Adventure spells and Training Hall submissions using IJudgeService / IProblemCatalog
/// when available, with a safe deterministic local evaluator when Judge is not yet merged on develop.
/// </summary>
internal sealed class KidsJudgeAdapter(IServiceProvider services) : IKidsJudgeAdapter
{
    public async Task<SpellEvaluationOutcome> EvaluateSpellAsync(
        QuestDefinition quest, string answerValue, CancellationToken ct = default)
    {
        var trimmed = (answerValue ?? string.Empty).Trim();
        var spell = quest.Spell;
        var hasMultiBlanks = spell.Blanks is { Count: > 0 };
        string code;
        string[] blankAnswers = Array.Empty<string>();

        if (hasMultiBlanks)
        {
            blankAnswers = trimmed.Split("||", StringSplitOptions.None)
                .Select(s => s.Trim())
                .ToArray();
            code = spell.FullCodeTemplate;
            for (var i = 0; i < spell.Blanks!.Count; i++)
            {
                var val = i < blankAnswers.Length ? blankAnswers[i] : string.Empty;
                code = code.Replace($"{{{{BLANK_{i + 1}}}}}", val, StringComparison.Ordinal);
            }
        }
        else
        {
            code = spell.FullCodeTemplate.Replace("{{BLANK}}", trimmed, StringComparison.Ordinal);
        }

        var judge = services.GetService<IJudgeService>();
        if (judge is not null)
        {
            var outcomes = new List<SpellTestOutcome>(spell.Tests.Count);
            var allPassed = true;

            foreach (var test in spell.Tests)
            {
                var run = await judge.RunAsync(new RunRequest(code, test.Input, TimeLimitMs: 1500, Language: "cpp"), ct);
                var passed = run.Verdict == Verdict.Accepted &&
                             NormalizeTokens(run.Output) == NormalizeTokens(test.ExpectedOutput);
                if (!passed)
                    allPassed = false;

                outcomes.Add(new SpellTestOutcome(
                    test.Name,
                    passed,
                    test.Hidden,
                    passed ? "passed" : DescribeKidVerdict(run.Verdict)));
            }

            var litCount = ComputeLitCount(quest, trimmed, allPassed);
            return new SpellEvaluationOutcome(
                allPassed,
                UsedLiveJudge: true,
                outcomes,
                litCount,
                allPassed ? spell.SuccessHeadline : spell.FailHeadline);
        }

        // Local deterministic fallback when Judge is absent on develop.
        if (hasMultiBlanks)
        {
            var blanks = spell.Blanks!;
            var allBlanksPassed = true;
            var blankOutcomes = new List<SpellTestOutcome>(blanks.Count);

            for (var i = 0; i < blanks.Count; i++)
            {
                var slot = blanks[i];
                var actual = i < blankAnswers.Length ? blankAnswers[i] : string.Empty;
                var slotMatch = string.Equals(
                    NormalizeCodeToken(actual),
                    NormalizeCodeToken(slot.ExpectedValue),
                    StringComparison.Ordinal);
                if (!slotMatch)
                    allBlanksPassed = false;

                blankOutcomes.Add(new SpellTestOutcome(
                    slot.Label,
                    slotMatch,
                    Hidden: false,
                    slotMatch ? "looks right" : "check this blank carefully"));
            }

            return new SpellEvaluationOutcome(
                allBlanksPassed,
                UsedLiveJudge: false,
                blankOutcomes,
                ComputeLitCount(quest, trimmed, allBlanksPassed),
                allBlanksPassed ? spell.SuccessHeadline : spell.FailHeadline);
        }

        var exactMatch = string.Equals(
            NormalizeCodeToken(trimmed),
            NormalizeCodeToken(spell.ExpectedValue),
            StringComparison.Ordinal);

        var fallbackOutcomes = spell.Tests
            .Select(t => new SpellTestOutcome(
                t.Name,
                exactMatch,
                t.Hidden,
                exactMatch ? "passed" : "not quite right yet"))
            .ToList();

        return new SpellEvaluationOutcome(
            exactMatch,
            UsedLiveJudge: false,
            fallbackOutcomes,
            ComputeLitCount(quest, trimmed, exactMatch),
            exactMatch ? spell.SuccessHeadline : spell.FailHeadline);
    }

    public async Task<TrainingRunOutcome> EvaluateTrainingAsync(
        int userId, TrainingProblemDefinition problem, string sourceCode, bool isSubmit, CancellationToken ct = default)
    {
        var code = sourceCode ?? string.Empty;
        var judge = services.GetService<IJudgeService>();
        var catalog = services.GetService<IProblemCatalog>();

        if (judge is not null)
        {
            if (isSubmit && catalog is not null)
            {
                var matches = await catalog.SearchAsync(problem.Slug, 5, ct);
                var match = matches.FirstOrDefault(p => p.Slug.Equals(problem.Slug, StringComparison.OrdinalIgnoreCase));
                if (match is not null)
                {
                    var result = await judge.SubmitAsync(new SubmitRequest(userId, match.Id, code, "cpp"), ct);
                    var passed = result.Verdict == Verdict.Accepted;
                    return new TrainingRunOutcome(
                        passed,
                        UsedLiveJudge: true,
                        $"{result.TestsPassed}/{result.TestsTotal} tests passed",
                        passed ? "Hope light sent across the stars!" : "Almost there — check your C++ code",
                        passed
                            ? $"Great job! You solved {problem.ProblemTitle} ({result.TestsPassed}/{result.TestsTotal} tests)."
                            : $"Verdict: {DescribeKidVerdict(result.Verdict)}. Try checking the hint below!",
                        result.Tests);
                }
            }

            var run = await judge.RunAsync(new RunRequest(code, problem.SampleInput, 2000, "cpp"), ct);
            var ok = run.Verdict == Verdict.Accepted &&
                     NormalizeTokens(run.Output) == NormalizeTokens(problem.ExpectedOutput);
            var verdict = ok ? Verdict.Accepted : (run.Verdict == Verdict.Accepted ? Verdict.WrongAnswer : run.Verdict);
            return new TrainingRunOutcome(
                ok,
                UsedLiveJudge: true,
                run.Output,
                ok ? "Hope light sent across the stars!" : "Let's check that output",
                ok
                    ? $"Your program printed \"{run.Output.Trim()}\", matching what home needed!"
                    : DescribeKidVerdict(verdict),
                [new TestResult("Sample test", verdict, run.TimeMs, Hidden: false)]);
        }

        // Pre-Judge offline fallback when IJudgeService is not registered in DI yet (no fake TestResult timings emitted)
        var localPassed = CheckLocalTrainingSolution(problem, code);
        var previewOutput = localPassed ? ComputeLocalPreviewOutput(problem) : "(Judge offline — check your C++ code)";
        return new TrainingRunOutcome(
            localPassed,
            UsedLiveJudge: false,
            previewOutput,
            localPassed ? "Hope light sent across the stars!" : "Let's polish this letter reply",
            localPassed
                ? "Verified structurally offline; real Judge test cases run automatically once IJudgeService is registered."
                : $"Double-check that your code uses the pattern from Course 1: {problem.Hint}",
            Tests: null);
    }

    public async Task<TrainingRunOutcome> EvaluateCourseTrialProblemAsync(
        CourseTrialItem item, string sourceCode, CancellationToken ct = default)
    {
        var code = sourceCode ?? string.Empty;
        var judge = services.GetService<IJudgeService>();
        if (judge is not null)
        {
            var run = await judge.RunAsync(new RunRequest(code, item.SampleInput ?? string.Empty, 2000, "cpp"), ct);
            var ok = run.Verdict == Verdict.Accepted &&
                     NormalizeTokens(run.Output) == NormalizeTokens(item.ExpectedOutput ?? string.Empty);
            var verdict = ok ? Verdict.Accepted : (run.Verdict == Verdict.Accepted ? Verdict.WrongAnswer : run.Verdict);
            return new TrainingRunOutcome(
                ok,
                UsedLiveJudge: true,
                run.Output,
                ok ? "Challenge passed!" : "Not quite matching sample output yet",
                ok
                    ? $"Output \"{run.Output.Trim()}\" matches the expected result!"
                    : DescribeKidVerdict(verdict),
                [new TestResult("Sample test", verdict, run.TimeMs, Hidden: false)]);
        }

        // Pre-Judge offline fallback when IJudgeService is not registered in DI yet
        var localOk = CheckLocalTrialProblem(item.Id, code);
        return new TrainingRunOutcome(
            localOk,
            UsedLiveJudge: false,
            localOk ? (item.ExpectedOutput ?? string.Empty) : "(Judge offline — check your C++ code)",
            localOk ? "Challenge passed!" : "Let's polish your C++ code",
            localOk
                ? $"Great! Your program matches the Course 3 pattern (expected output {item.ExpectedOutput})."
                : (item.Hint ?? "Check your loop, modulo, or string indexing logic."),
            Tests: null);
    }

    private static bool CheckLocalTrialProblem(string itemId, string code)
    {
        if (!code.Contains("main", StringComparison.Ordinal) ||
            !code.Contains("cout", StringComparison.Ordinal) ||
            !code.Contains("cin", StringComparison.Ordinal))
        {
            return false;
        }

        return itemId switch
        {
            "i-a-code" => (code.Contains("while", StringComparison.Ordinal) || code.Contains("for", StringComparison.Ordinal)) &&
                          code.Contains("% 10", StringComparison.Ordinal) &&
                          (code.Contains("/= 10", StringComparison.Ordinal) || code.Contains("/ 10", StringComparison.Ordinal)),
            "i-b-code" => (code.Contains("for", StringComparison.Ordinal) || code.Contains("while", StringComparison.Ordinal)) &&
                          code.Contains("'S'", StringComparison.Ordinal) &&
                          (code.Contains("size()", StringComparison.Ordinal) || code.Contains("length()", StringComparison.Ordinal) || code.Contains(": s", StringComparison.Ordinal)),
            "i-c-code" => (code.Contains("for", StringComparison.Ordinal) || code.Contains("while", StringComparison.Ordinal)) &&
                          code.Contains("% 2", StringComparison.Ordinal) &&
                          code.Contains("== 0", StringComparison.Ordinal),
            _ => false
        };
    }

    private static string ComputeLocalPreviewOutput(TrainingProblemDefinition problem)
    {
        var tokens = (problem.SampleInput ?? string.Empty)
            .Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries);

        return problem.Slug switch
        {
            "kids-hello-medina" => "Salam Medina!",
            "kids-two-stars-sum" when tokens.Length >= 2 &&
                                      int.TryParse(tokens[0], out var a) &&
                                      int.TryParse(tokens[1], out var b)
                => (a + b).ToString(),
            "kids-sum-one-to-n" when tokens.Length >= 1 && int.TryParse(tokens[0], out var n) && n >= 0
                => (n * (n + 1) / 2).ToString(),
            _ => problem.ExpectedOutput
        };
    }

    private static int ComputeLitCount(QuestDefinition quest, string answer, bool passed)
    {
        if (!string.Equals(quest.Spell.SceneKind, "lanterns", StringComparison.OrdinalIgnoreCase))
            return passed ? 3 : 1;

        var parts = (answer ?? string.Empty).Split("||", StringSplitOptions.None);
        foreach (var part in parts)
        {
            if (int.TryParse(part.Trim(), out var count))
                return Math.Clamp(count, 0, 5);
        }

        return passed ? 3 : 0;
    }

    private static bool CheckLocalTrainingSolution(TrainingProblemDefinition problem, string code)
    {
        var hasMain = code.Contains("main", StringComparison.Ordinal) && code.Contains("cout", StringComparison.Ordinal);
        if (!hasMain)
            return false;

        return problem.Slug switch
        {
            "kids-hello-medina" => code.Contains("Salam Medina!", StringComparison.Ordinal),
            "kids-two-stars-sum" => code.Contains("cin", StringComparison.Ordinal) && code.Contains("+", StringComparison.Ordinal),
            "kids-sum-one-to-n" => code.Contains("cin", StringComparison.Ordinal) &&
                                   (code.Contains("for", StringComparison.Ordinal) || code.Contains("while", StringComparison.Ordinal)) &&
                                   code.Contains("+=", StringComparison.Ordinal),
            _ => false
        };
    }

    private static string DescribeKidVerdict(Verdict verdict) => verdict switch
    {
        Verdict.Accepted => "passed",
        Verdict.WrongAnswer => "output was different from what the Medina expected",
        Verdict.CompilationError => "spelling error in the C++ spell",
        Verdict.TimeLimit => "the loop kept spinning too long",
        Verdict.RuntimeError => "the spell tripped while running",
        _ => "let's try running again"
    };

    private static string NormalizeTokens(string text)
        => Regex.Replace((text ?? string.Empty).Trim(), @"\s+", " ");

    private static string NormalizeCodeToken(string text)
        => Regex.Replace((text ?? string.Empty).Trim(), @"\s+", " ");
}

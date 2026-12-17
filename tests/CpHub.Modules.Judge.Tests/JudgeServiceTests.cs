using CpHub.Contracts;
using CpHub.Modules.Judge.Application;
using CpHub.Modules.Judge.Application.UseCases;
using CpHub.Modules.Judge.Domain;
using CpHub.Modules.Judge.Infrastructure;
using CpHub.SharedKernel;

namespace CpHub.Modules.Judge.Tests;

public class JudgeServiceTests
{
    private sealed class RecordingEventBus : IEventBus
    {
        public List<IDomainEvent> Published { get; } = [];

        public Task PublishAsync<T>(T @event, CancellationToken ct = default) where T : IDomainEvent
        {
            Published.Add(@event);
            return Task.CompletedTask;
        }
    }

    private sealed class FixedClock(DateTime utcNow) : IClock
    {
        public DateTime UtcNow => utcNow;
        public DateOnly TunisToday => DateOnly.FromDateTime(utcNow);
    }

    private sealed class InlineQueue(SubmissionEvaluationPipeline pipeline) : ISubmissionQueue
    {
        public int PendingCount => 0;

        public Task<SubmissionResult> EnqueueAndWaitAsync(SubmissionWorkItem item, CancellationToken ct = default)
            => pipeline.ExecuteAsync(item, ct);
    }

    private sealed class HarnessStubRunner : IJudgeRunner
    {
        public Task<RunResult> CompileAndRunAsync(RunRequest request, CancellationToken ct = default)
            => Task.FromResult(new RunResult(Verdict.Accepted, "EVENT:lantern 0\nEVENT:lantern 1\nEVENT:lantern 2\nOK", null, 8));
    }

    private sealed class ExactMatchStubRunner(IReadOnlyDictionary<string, string> outputsByInput) : IJudgeRunner
    {
        public Task<RunResult> CompileAndRunAsync(RunRequest request, CancellationToken ct = default)
        {
            var output = outputsByInput.TryGetValue(request.Input, out var matched) ? matched : string.Empty;
            return Task.FromResult(new RunResult(Verdict.Accepted, output, null, 10));
        }
    }

    private static (
        JudgeService Judge,
        ProblemCatalogService Catalog,
        JudgeSearchSource Search,
        GetProblemPageHandler PageHandler,
        GetPracticeListHandler ListHandler,
        GetSubmissionsHandler SubmissionsHandler,
        RecordingEventBus Bus,
        InMemoryJudgeRepository Repo,
        InMemoryJudgeDocumentStore Docs) CreateSut(IJudgeRunner? customRunner = null, IOutputChecker? customChecker = null)
    {
        var (problems, testSets) = SeedData.Create();
        var repo = new InMemoryJudgeRepository(problems);
        var docs = new InMemoryJudgeDocumentStore(testSets);
        var runner = customRunner ?? new FakeJudgeRunner();
        var checker = customChecker ?? new TokenOutputChecker();
        var scanner = new ForbiddenApiScanner();
        var clock = new FixedClock(new DateTime(2026, 12, 14, 19, 0, 0, DateTimeKind.Utc));
        var bus = new RecordingEventBus();

        var pipeline = new SubmissionEvaluationPipeline(runner, checker, scanner, repo, docs, clock, bus);
        var queue = new InlineQueue(pipeline);
        var runHandler = new RunCodeHandler(runner, scanner);
        var submitHandler = new SubmitCodeHandler(repo, docs, queue, clock);

        return (
            new JudgeService(runHandler, submitHandler, repo, docs),
            new ProblemCatalogService(repo),
            new JudgeSearchSource(repo),
            new GetProblemPageHandler(repo, docs),
            new GetPracticeListHandler(repo),
            new GetSubmissionsHandler(repo),
            bus,
            repo,
            docs);
    }

    [Fact]
    public async Task SeedData_provides_20_problems_and_empty_starter_template()
    {
        var (_, catalog, _, pageHandler, listHandler, _, _, _, _) = CreateSut();

        var list = await listHandler.HandleAsync(new GetPracticeListQuery(null, null, 1, true));
        var page = await pageHandler.HandleAsync(new GetProblemPageQuery("sum-of-evens", 1, true));
        var info = await catalog.GetAsync(1);

        Assert.Equal(20, list.Problems.Count);
        Assert.NotNull(info);
        Assert.Equal("sum-of-evens", info!.Slug);
        Assert.True(page.IsSuccess);
        Assert.Equal(CppTemplates.EmptyCpp17, page.Value!.SourceCode);
        Assert.DoesNotContain("s += i", page.Value.SourceCode, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_blocks_forbidden_apis_and_invalid_cpp()
    {
        var (judge, _, _, _, _, _, _, _, _) = CreateSut();

        var invalid = await judge.RunAsync(new RunRequest("int broken(", "10"));
        var forbidden = await judge.RunAsync(new RunRequest("#include <cstdlib>\nint main(){ system(\"ls\"); }", "10"));

        Assert.Equal(Verdict.CompilationError, invalid.Verdict);
        Assert.Equal(Verdict.CompilationError, forbidden.Verdict);
        Assert.Contains("Forbidden API", forbidden.CompileLog, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SubmitAsync_publishes_ProblemSolved_only_on_first_accepted()
    {
        var stubOutputs = new Dictionary<string, string>
        {
            ["10\n"] = "30",
            ["1\n"] = "0",
            ["100\n"] = "2550",
            ["1000000\n"] = "250000500000"
        };
        var (judge, _, _, _, _, submissionsHandler, bus, _, _) = CreateSut(new ExactMatchStubRunner(stubOutputs));
        const string validCode = """
            #include <bits/stdc++.h>
            using namespace std;
            int main() { return 0; }
            """;

        var first = await judge.SubmitAsync(new SubmitRequest(1, 1, validCode));
        var second = await judge.SubmitAsync(new SubmitRequest(1, 1, validCode));

        Assert.Equal(Verdict.Accepted, first.Verdict);
        Assert.Equal(first.TestsTotal, first.TestsPassed);
        Assert.Equal(Verdict.Accepted, second.Verdict);

        var solvedEvents = bus.Published.OfType<ProblemSolved>().ToList();
        Assert.Single(solvedEvents);
        Assert.Equal(1, solvedEvents[0].UserId);
        Assert.Equal(1, solvedEvents[0].ProblemId);

        var history = await submissionsHandler.HandleAsync(new GetSubmissionsQuery(1));
        Assert.Equal(2, history.Submissions.Count);
    }

    [Fact]
    public async Task SubmitAsync_rejects_empty_template_with_wrong_answer_when_no_compiler()
    {
        var (judge, _, _, _, _, _, bus, _, _) = CreateSut();

        var result = await judge.SubmitAsync(new SubmitRequest(3, 1, CppTemplates.EmptyCpp17));

        Assert.Equal(Verdict.WrongAnswer, result.Verdict);
        Assert.Empty(bus.Published);
    }

    [Fact]
    public async Task SubmitAsync_stops_after_first_failing_test_and_marks_remaining_pending()
    {
        var (judge, _, _, _, _, _, bus, _, _) = CreateSut();

        var wa = await judge.SubmitAsync(new SubmitRequest(2, 1, "int main() { /* // WA */ return 0; }"));
        var tle = await judge.SubmitAsync(new SubmitRequest(2, 1, "int main() { while (true) {} }"));

        Assert.Equal(Verdict.WrongAnswer, wa.Verdict);
        Assert.Equal(Verdict.WrongAnswer, wa.Tests[0].Verdict);
        Assert.Equal(Verdict.Pending, wa.Tests[1].Verdict);
        Assert.Equal(Verdict.TimeLimit, tle.Verdict);
        Assert.Empty(bus.Published);
    }

    [Fact]
    public async Task SubmitAsync_extracts_events_for_kids_harness_problem()
    {
        var now = DateTime.UtcNow;

        var kidsRepo = new InMemoryJudgeRepository(
        [
            new Problem(99, "lantern-souk", "Lantern Souk", "Light 3 lanterns", "Loops", 1, 1000, 128,
                ProblemKind.KidsHarness, false, "", "", [], [1], now)
        ]);
        var kidsDocs = new InMemoryJudgeDocumentStore(
        [
            new JudgeTestSet(99, [new JudgeTestCase("3 lanterns", "", "EVENT:lantern 0 EVENT:lantern 1 EVENT:lantern 2 OK", false)], "{{USER_CODE}}")
        ]);
        var bus = new RecordingEventBus();
        var clock = new FixedClock(now);
        var runner = new HarnessStubRunner();
        var scanner = new ForbiddenApiScanner();
        var pipeline = new SubmissionEvaluationPipeline(runner, new TokenOutputChecker(), scanner, kidsRepo, kidsDocs, clock, bus);
        var submitHandler = new SubmitCodeHandler(kidsRepo, kidsDocs, new InlineQueue(pipeline), clock);
        var kidsJudge = new JudgeService(new RunCodeHandler(runner, scanner), submitHandler, kidsRepo, kidsDocs);

        var result = await kidsJudge.SubmitAsync(new SubmitRequest(5, 99, "int main() { return 0; }"));

        Assert.Equal(Verdict.Accepted, result.Verdict);
        Assert.Equal(["lantern 0", "lantern 1", "lantern 2"], result.Events);
    }

    [Fact]
    public async Task SearchSource_returns_practice_urls()
    {
        var (_, _, search, _, _, _, _, _, _) = CreateSut();

        var hits = await search.SearchAsync("Sum of evens", 5);

        Assert.Equal("problem", search.Kind);
        Assert.Single(hits);
        Assert.Equal("/practice/sum-of-evens", hits[0].Url);
    }

    [Fact]
    public async Task LocalProcessRunner_compiles_and_judges_real_cpp17_when_gpp_installed()
    {
        var localRunner = new LocalProcessRunner();
        Assert.True(localRunner.IsCompilerAvailable(), "Expected MinGW-w64 g++ to be available.");

        var (judge, _, _, _, _, _, bus, _, _) = CreateSut(localRunner, new TokenOutputChecker());

        const string correctSolution = """
            #include <bits/stdc++.h>
            using namespace std;
            int main() {
                long long n;
                cin >> n;
                long long k = n / 2;
                cout << k * (k + 1) << "\n";
                return 0;
            }
            """;

        const string wrongSolution = """
            #include <bits/stdc++.h>
            using namespace std;
            int main() {
                long long n;
                cin >> n;
                cout << n << "\n";
                return 0;
            }
            """;

        var ac = await judge.SubmitAsync(new SubmitRequest(10, 1, correctSolution));
        var wa = await judge.SubmitAsync(new SubmitRequest(11, 1, wrongSolution));
        var ce = await judge.RunAsync(new RunRequest("int main( { return 0; }", "10"));

        Assert.Equal(Verdict.Accepted, ac.Verdict);
        Assert.Equal(ac.TestsTotal, ac.TestsPassed);
        Assert.Single(bus.Published.OfType<ProblemSolved>());

        Assert.Equal(Verdict.WrongAnswer, wa.Verdict);
        Assert.Equal(Verdict.CompilationError, ce.Verdict);
    }
}

using CpHub.Contracts;
using CpHub.Infrastructure.Shared;
using CpHub.Infrastructure.Shared.Codeforces;
using CpHub.Infrastructure.Shared.Events;
using CpHub.Infrastructure.Shared.Files;
using CpHub.Infrastructure.Shared.Time;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CpHub.Infrastructure.Shared.Tests;

public class EventBusTests
{
    private sealed class Counter { public List<string> Calls { get; } = []; }

    private sealed class FirstHandler(Counter c) : IEventHandler<ProblemSolved>
    {
        public Task HandleAsync(ProblemSolved e, CancellationToken ct = default) { c.Calls.Add($"first:{e.ProblemId}"); return Task.CompletedTask; }
    }

    private sealed class FailingHandler : IEventHandler<ProblemSolved>
    {
        public Task HandleAsync(ProblemSolved e, CancellationToken ct = default) => throw new InvalidOperationException("boom");
    }

    private sealed class LastHandler(Counter c) : IEventHandler<ProblemSolved>
    {
        public Task HandleAsync(ProblemSolved e, CancellationToken ct = default) { c.Calls.Add($"last:{e.ProblemId}"); return Task.CompletedTask; }
    }

    [Fact]
    public async Task Publish_calls_every_handler_and_skips_a_failing_one()
    {
        var services = new ServiceCollection()
            .AddSingleton<Counter>()
            .AddEventHandler<ProblemSolved, FirstHandler>()
            .AddEventHandler<ProblemSolved, FailingHandler>()
            .AddEventHandler<ProblemSolved, LastHandler>()
            .BuildServiceProvider();

        var bus = new InProcessEventBus(services, NullLogger<InProcessEventBus>.Instance);
        await bus.PublishAsync(new ProblemSolved(1, 42));

        Assert.Equal(["first:42", "last:42"], services.GetRequiredService<Counter>().Calls);
    }

    [Fact]
    public async Task Publish_without_handlers_does_nothing()
    {
        var bus = new InProcessEventBus(new ServiceCollection().BuildServiceProvider(), NullLogger<InProcessEventBus>.Instance);
        await bus.PublishAsync(new LessonCompleted(1, 2));
    }
}

public class LocalFileStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "cphub-tests-" + Guid.NewGuid().ToString("N"));

    private sealed class Env(string root) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "tests";
        public string ContentRootPath { get; set; } = root;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private LocalFileStorage Create() =>
        new(Options.Create(new FileStorageOptions { Root = "uploads" }), new Env(_root));

    [Fact]
    public async Task Save_open_delete_roundtrip()
    {
        var storage = Create();
        var key = await storage.SaveAsync(new MemoryStream([1, 2, 3]), "notes.pdf");

        Assert.EndsWith(".pdf", key);
        await using (var s = await storage.OpenAsync(key))
        {
            Assert.NotNull(s);
            var copy = new MemoryStream();
            await s!.CopyToAsync(copy);
            Assert.Equal([1, 2, 3], copy.ToArray());
        }

        await storage.DeleteAsync(key);
        Assert.Null(await storage.OpenAsync(key));
    }

    [Fact]
    public async Task Malicious_names_and_keys_cannot_escape_the_root()
    {
        var storage = Create();
        var key = await storage.SaveAsync(new MemoryStream([1]), "../../etc/passwd");
        Assert.DoesNotContain("..", key);

        Assert.Null(await storage.OpenAsync("../../../etc/passwd"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }
}

public class CodeforcesAdapterTests
{
    [Fact]
    public async Task Contest_source_returns_only_upcoming_contests_as_online_events()
    {
        var contests = await new CodeforcesContestSource(new FakeCodeforcesClient()).GetUpcomingAsync();

        Assert.Equal(3, contests.Count);
        Assert.All(contests, c => Assert.Equal(EventMode.Online, c.Mode));
        Assert.All(contests, c => Assert.True(c.EndUtc > c.StartUtc));
        Assert.True(contests.SequenceEqual(contests.OrderBy(c => c.StartUtc)));
    }

    [Fact]
    public async Task Submission_source_keeps_only_accepted_submissions()
    {
        var accepted = await new CodeforcesSubmissionSource(new FakeCodeforcesClient()).GetAcceptedAsync("tourist");

        Assert.Equal(9, accepted.Count); // 12 fake submissions, every 4th is WRONG_ANSWER
        Assert.Equal(accepted.Count, accepted.Select(a => a.ExternalId).Distinct().Count());
    }

    [Theory]
    [InlineData("tourist", true)]
    [InlineData("a_b.c-1", true)]
    [InlineData("ab", false)]
    [InlineData("bad handle", false)]
    [InlineData("x&count=1", false)]
    public void Handle_validation(string handle, bool valid) => Assert.Equal(valid, CodeforcesHandle.IsValid(handle));
}

public class SystemClockTests
{
    [Fact]
    public void Tunis_is_utc_plus_one()
    {
        var utc = new DateTime(2026, 12, 22, 23, 30, 0, DateTimeKind.Utc);
        Assert.Equal(new DateTime(2026, 12, 23, 0, 30, 0), SystemClock.ToTunis(utc));
        Assert.Equal(utc, SystemClock.FromTunis(new DateTime(2026, 12, 23, 0, 30, 0)));
    }
}

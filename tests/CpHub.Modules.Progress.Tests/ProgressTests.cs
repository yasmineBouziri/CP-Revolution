using CpHub.Contracts;
using CpHub.Infrastructure.Shared.Codeforces;
using CpHub.Modules.Progress.Application;
using CpHub.Modules.Progress.Domain;
using CpHub.Modules.Progress.Infrastructure;
using CpHub.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CpHub.Modules.Progress.Tests;

internal sealed class FixedClock(DateTime utcNow) : IClock
{
    public DateTime UtcNow { get; set; } = utcNow;
    public DateOnly TunisToday => DateOnly.FromDateTime(UtcNow.AddHours(1));
}

internal sealed class RecordingNotifications : INotificationService
{
    public List<NotificationRequest> Sent { get; } = [];
    public Task SendAsync(NotificationRequest request, CancellationToken ct = default) { Sent.Add(request); return Task.CompletedTask; }
}

internal sealed class StubSubmissions(params ExternalSubmission[] items) : ISubmissionSource
{
    public Task<IReadOnlyList<ExternalSubmission>> GetAcceptedAsync(string handle, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<ExternalSubmission>>(items);
}

public class StreakCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 12, 22);

    [Fact]
    public void No_activity_means_no_streak() => Assert.Equal(new StreakInfo(0, 0, null), StreakCalculator.Compute([], Today));

    [Fact]
    public void Run_ending_today_counts()
        => Assert.Equal(3, StreakCalculator.Compute([Today.AddDays(-2), Today.AddDays(-1), Today], Today).Current);

    [Fact]
    public void Run_ending_yesterday_is_still_alive()
        => Assert.Equal(2, StreakCalculator.Compute([Today.AddDays(-2), Today.AddDays(-1)], Today).Current);

    [Fact]
    public void A_missed_day_resets_current_but_keeps_longest()
    {
        var s = StreakCalculator.Compute([Today.AddDays(-10), Today.AddDays(-9), Today.AddDays(-8), Today.AddDays(-3)], Today);
        Assert.Equal(0, s.Current);
        Assert.Equal(3, s.Longest);
    }

    [Fact]
    public void Several_activities_on_one_day_count_once()
        => Assert.Equal(1, StreakCalculator.Compute([Today, Today, Today], Today).Current);
}

public class ActivityRecorderTests
{
    private readonly FixedClock _clock = new(new DateTime(2026, 12, 22, 10, 0, 0, DateTimeKind.Utc));
    private readonly InMemoryProgressStore _store = new();
    private readonly RecordingNotifications _notifications = new();

    internal ActivityRecorder Recorder()
    {
        var sp = new ServiceCollection().AddSingleton<INotificationService>(_notifications).BuildServiceProvider();
        IBadgeRule[] rules = [new FirstSolveBadge(), new SevenDayStreakBadge(), new FirstContestBadge()];
        return new ActivityRecorder(_store, rules, _clock, sp, NullLogger<ActivityRecorder>.Instance);
    }

    [Fact]
    public async Task Same_kind_and_key_is_counted_once()
    {
        var r = Recorder();
        await r.RecordAsync(1, ActivityKinds.ProblemSolved, "problem:5", 10);
        await r.RecordAsync(1, ActivityKinds.ProblemSolved, "problem:5", 10);

        var s = await r.SnapshotAsync(1, default);
        Assert.Equal(10, s.Xp);
        Assert.Equal(1, s.Solved);
    }

    [Fact]
    public async Task First_solve_awards_a_badge_once_and_notifies()
    {
        var r = Recorder();
        await r.RecordAsync(1, ActivityKinds.ProblemSolved, "problem:1", 10);
        await r.RecordAsync(1, ActivityKinds.ProblemSolved, "problem:2", 10);

        Assert.Equal(["first-solve"], (await _store.BadgesAsync(1)).Select(b => b.Code));
        Assert.Single(_notifications.Sent, n => n.Type == "badge");
    }

    [Fact]
    public async Task Seven_days_in_a_row_award_the_streak_badge()
    {
        var r = Recorder();
        for (var d = 6; d >= 0; d--)
            await r.RecordAtAsync(1, ActivityKinds.LessonCompleted, $"lesson:{d}", 5, _clock.UtcNow.AddDays(-d));

        Assert.Equal(7, (await r.SnapshotAsync(1, default)).Streak.Current);
        Assert.Contains(await _store.BadgesAsync(1), b => b.Code == "7-day-streak");
    }

    [Fact]
    public async Task Event_registration_gives_a_badge_but_no_streak()
    {
        var r = Recorder();
        await r.RecordAsync(1, ActivityKinds.EventRegistration, "event:3", 0);

        Assert.Equal(0, (await r.SnapshotAsync(1, default)).Streak.Current);
        Assert.Contains(await _store.BadgesAsync(1), b => b.Code == "first-contest");
    }

    [Fact]
    public async Task Day_follows_Tunis_midnight()
    {
        var r = Recorder();
        // 23:30 UTC on the 21st is 00:30 on the 22nd in Tunis
        await r.RecordAtAsync(1, ActivityKinds.LessonCompleted, "lesson:x", 5, new DateTime(2026, 12, 21, 23, 30, 0, DateTimeKind.Utc));
        Assert.Equal(new DateOnly(2026, 12, 22), (await _store.ActivitiesAsync(1)).Single().TunisDate);
    }

    [Fact]
    public async Task Codeforces_sync_counts_each_problem_once_even_when_run_twice()
    {
        var r = Recorder();
        var account = await _store.AddAccountAsync(1, Platforms.Codeforces, "tourist", "cphub-abc");
        account.IsVerified = true;
        var at = _clock.UtcNow.AddDays(-1);
        var source = new StubSubmissions(
            new ExternalSubmission("1", "1900A", at),
            new ExternalSubmission("2", "1900A", at.AddMinutes(5)), // same problem solved again
            new ExternalSubmission("3", "1900B", at));
        var sync = new CodeforcesSync(source, r, _store, _clock, Options.Create(new ProgressOptions()), NullLogger<CodeforcesSync>.Instance);

        Assert.Equal(2, await sync.SyncAsync(account));
        Assert.Equal(0, await sync.SyncAsync(account));
        Assert.NotNull(account.LastSyncedAt);
    }
}

public class LinkedAccountTests
{
    private readonly InMemoryProgressStore _store = new();
    private readonly IOptions<CodeforcesOptions> _fakeCf = Options.Create(new CodeforcesOptions { UseFake = true });

    [Fact]
    public async Task Invalid_handles_are_refused()
    {
        var r = await new LinkHandleHandler(_store, _fakeCf).HandleAsync(new LinkHandleCommand(1, "bad handle!"));
        Assert.Equal(ProgressErrors.InvalidHandle, r.Error);
    }

    [Fact]
    public async Task A_handle_belongs_to_one_account()
    {
        var link = new LinkHandleHandler(_store, _fakeCf);
        Assert.True((await link.HandleAsync(new LinkHandleCommand(1, "petr"))).IsSuccess);
        Assert.Equal(ProgressErrors.HandleTaken, (await link.HandleAsync(new LinkHandleCommand(2, "PETR"))).Error);
    }

    [Fact]
    public async Task Verification_needs_the_code_in_the_profile()
    {
        var clock = new FixedClock(DateTime.UtcNow);
        var recorder = new ActivityRecorder(_store, [], clock, new ServiceCollection().BuildServiceProvider(), NullLogger<ActivityRecorder>.Instance);
        var sync = new CodeforcesSync(new StubSubmissions(), recorder, _store, clock, Options.Create(new ProgressOptions()), NullLogger<CodeforcesSync>.Instance);
        var fake = new FakeCodeforcesClient();
        var verify = new VerifyHandleHandler(_store, fake, sync, NullLogger<VerifyHandleHandler>.Instance);

        var linked = await new LinkHandleHandler(_store, Options.Create(new CodeforcesOptions())).HandleAsync(new LinkHandleCommand(1, "verify_me"));
        Assert.Equal(ProgressErrors.CodeMissing, (await verify.HandleAsync(new VerifyHandleCommand(1))).Error);

        FakeCodeforcesClient.FirstNames["verify_me"] = $"Ali {linked.Value!.VerificationCode}";
        Assert.True((await verify.HandleAsync(new VerifyHandleCommand(1))).IsSuccess);
        Assert.True((await _store.GetAccountAsync(1, Platforms.Codeforces))!.IsVerified);
    }
}

public class HeatmapTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(3, 2)]
    [InlineData(6, 3)]
    [InlineData(20, 4)]
    public void Intensity_buckets(int count, int level) => Assert.Equal(level, ProgressQueries.Intensity(count));
}

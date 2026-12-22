using CpHub.Contracts;
using CpHub.Modules.Calendar.Application;
using CpHub.Modules.Calendar.Domain;
using CpHub.Modules.Calendar.Infrastructure;
using CpHub.Modules.Calendar.Web.ViewModels;
using CpHub.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CpHub.Modules.Calendar.Tests;

internal sealed class FixedClock(DateTime utcNow) : IClock
{
    public DateTime UtcNow { get; set; } = utcNow;
    public DateOnly TunisToday => DateOnly.FromDateTime(UtcNow.AddHours(1));
}

internal sealed class RecordingBus : IEventBus
{
    public List<object> Events { get; } = [];
    public Task PublishAsync<T>(T e, CancellationToken ct = default) where T : IDomainEvent { Events.Add(e!); return Task.CompletedTask; }
}

internal sealed class RecordingNotifications : INotificationService
{
    public List<NotificationRequest> Sent { get; } = [];
    public Task SendAsync(NotificationRequest r, CancellationToken ct = default) { Sent.Add(r); return Task.CompletedTask; }
}

internal sealed class StubContests(params ContestInfo[] items) : IContestSource
{
    public Task<IReadOnlyList<ContestInfo>> GetUpcomingAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ContestInfo>>(items);
}

public class CalendarTestBase
{
    // Tuesday 22 Dec 2026, 10:00 UTC = 11:00 Tunis
    internal readonly FixedClock Clock = new(new DateTime(2026, 12, 22, 10, 0, 0, DateTimeKind.Utc));
    internal readonly InMemoryCalendarStore Store = new();

    public CalendarTestBase() => SeedData.Sources(Store);

    internal async Task<CalendarEvent> AddAsync(int sourceId, EventMode mode, DateTime startUtc, double hours = 2, bool publish = true)
    {
        var e = await Store.AddEventAsync(id => new CalendarEvent { Id = id, SourceId = sourceId, Title = $"Event {id}", Mode = mode, StartUtc = startUtc, EndUtc = startUtc.AddHours(hours) });
        if (publish) e.Publish();
        return e;
    }
}

public class EventSpecTests : CalendarTestBase
{
    [Fact]
    public async Task Mode_and_source_filters_combine()
    {
        var at = Clock.UtcNow.AddDays(1);
        await AddAsync(1, EventMode.Online, at);   // Codeforces online
        await AddAsync(4, EventMode.Onsite, at);   // ACM ENSI onsite
        await AddAsync(4, EventMode.Online, at);   // ACM ENSI online
        await AddAsync(4, EventMode.Online, at, publish: false); // draft: never shown

        var spec = EventSpec.Published().And(EventSpec.Mode(EventMode.Online)).And(EventSpec.FromSources([4]));
        var found = await Store.EventsAsync(spec.ToExpression());

        var e = Assert.Single(found);
        Assert.Equal(4, e.SourceId);
        Assert.Equal(EventMode.Online, e.Mode);
    }

    [Fact]
    public void Multi_day_events_occur_on_every_day_they_touch()
    {
        var start = GetCalendarPageHandler.ToUtc(new DateOnly(2027, 1, 15)).AddHours(9);
        var e = new CalendarEvent { Id = 1, SourceId = 5, Title = "Finals", StartUtc = start, EndUtc = start.AddHours(30) };

        Assert.True(GetCalendarPageHandler.OccursOn(e, new DateOnly(2027, 1, 15)));
        Assert.True(GetCalendarPageHandler.OccursOn(e, new DateOnly(2027, 1, 16)));
        Assert.False(GetCalendarPageHandler.OccursOn(e, new DateOnly(2027, 1, 17)));
    }

    [Fact]
    public void Status_moves_are_guarded()
    {
        var e = new CalendarEvent { Id = 1, SourceId = 1, Title = "x" };
        Assert.True(e.Publish().IsSuccess);
        Assert.True(e.Reject().IsFailure); // a published event cannot be "rejected", only cancelled
        Assert.True(e.Cancel().IsSuccess);
        Assert.True(e.Publish().IsFailure);
    }
}

public class CalendarPageTests : CalendarTestBase
{
    [Fact]
    public async Task Month_grid_starts_on_monday_and_marks_dots_and_going()
    {
        var onsite = await AddAsync(4, EventMode.Onsite, GetCalendarPageHandler.ToUtc(new DateOnly(2026, 12, 24)).AddHours(9));
        await AddAsync(1, EventMode.Online, GetCalendarPageHandler.ToUtc(new DateOnly(2026, 12, 24)).AddHours(15));
        await Store.AddRegistrationAsync(7, onsite.Id, Clock.UtcNow);

        var page = await new GetCalendarPageHandler(Store, Clock).HandleAsync(
            new GetCalendarPageQuery(7, 2026, 12, CalendarTab.All, new DateOnly(2026, 12, 24), [], false));

        Assert.Equal(DayOfWeek.Monday, page.Days[0].Date.DayOfWeek);
        Assert.Equal(0, page.Days.Count % 7);
        var day = page.Days.Single(d => d.Date == new DateOnly(2026, 12, 24));
        Assert.True(day.HasOnline && day.HasOnsite && day.Going);
        Assert.Equal(2, page.DayEvents.Count);
        Assert.Contains(page.DayEvents, e => e.Registration == RegistrationState.Going);
        Assert.Equal("December 2026", page.MonthTitle);
    }

    [Fact]
    public async Task My_calendar_shows_followed_sources_and_my_registrations_only()
    {
        var day = GetCalendarPageHandler.ToUtc(new DateOnly(2026, 12, 28)).AddHours(10);
        var followedEvent = await AddAsync(3, EventMode.Onsite, day);
        var registered = await AddAsync(1, EventMode.Online, day);
        await AddAsync(5, EventMode.Online, day); // neither
        await Store.ToggleFollowAsync(7, 3);
        await Store.AddRegistrationAsync(7, registered.Id, Clock.UtcNow);

        var page = await new GetCalendarPageHandler(Store, Clock).HandleAsync(
            new GetCalendarPageQuery(7, 2026, 12, CalendarTab.Mine, new DateOnly(2026, 12, 28), [], false));

        Assert.Equal(new[] { followedEvent.Id, registered.Id }.Order(), page.DayEvents.Select(e => e.Id).Order());
    }
}

public class RegistrationTests : CalendarTestBase
{
    [Fact]
    public async Task Going_creates_future_reminders_and_publishes_once()
    {
        var e = await AddAsync(1, EventMode.Online, Clock.UtcNow.AddHours(5));
        var bus = new RecordingBus();
        var handler = new RegisterHandler(Store, Clock, bus);

        // 1 day before is already past; "nonsense" is ignored
        Assert.True((await handler.HandleAsync(new RegisterCommand(7, e.Id, ["1d", "1h", "15m", "nonsense"]))).IsSuccess);
        Assert.True((await handler.HandleAsync(new RegisterCommand(7, e.Id, ["1h"]))).IsSuccess);

        var reg = await Store.GetRegistrationAsync(7, e.Id);
        Assert.Equal(2, (await Store.RemindersAsync(reg!.Id)).Count);
        Assert.Single(bus.Events.OfType<RegistrationCreated>());
    }

    [Fact]
    public async Task Cannot_register_for_a_past_or_draft_event()
    {
        var past = await AddAsync(1, EventMode.Online, Clock.UtcNow.AddDays(-2));
        var draft = await AddAsync(1, EventMode.Online, Clock.UtcNow.AddDays(2), publish: false);
        var handler = new RegisterHandler(Store, Clock, new RecordingBus());

        Assert.Equal(CalendarErrors.EventOver, (await handler.HandleAsync(new RegisterCommand(7, past.Id, []))).Error);
        Assert.Equal(CalendarErrors.EventNotFound, (await handler.HandleAsync(new RegisterCommand(7, draft.Id, []))).Error);
    }

    [Fact]
    public async Task Due_reminders_are_sent_once_and_unregistering_removes_pending_ones()
    {
        var e = await AddAsync(1, EventMode.Online, Clock.UtcNow.AddHours(2));
        await new RegisterHandler(Store, Clock, new RecordingBus()).HandleAsync(new RegisterCommand(7, e.Id, ["1h", "15m"]));

        var notifications = new RecordingNotifications();
        var sp = new ServiceCollection().AddSingleton<INotificationService>(notifications).BuildServiceProvider();
        var dispatcher = new ReminderDispatcher(Store, Clock, sp, NullLogger<ReminderDispatcher>.Instance);

        Clock.UtcNow = Clock.UtcNow.AddHours(1).AddMinutes(1); // the "1 hour before" reminder is now due
        Assert.Equal(1, await dispatcher.DispatchAsync());
        Assert.Equal(0, await dispatcher.DispatchAsync());
        Assert.Equal("reminder", Assert.Single(notifications.Sent).Type);

        await new UnregisterHandler(Store).HandleAsync(new UnregisterCommand(7, e.Id));
        Clock.UtcNow = Clock.UtcNow.AddMinutes(50);
        Assert.Equal(0, await dispatcher.DispatchAsync());
    }
}

public class ImportAndModerationTests : CalendarTestBase
{
    [Fact]
    public async Task Import_is_idempotent_and_updates_moved_rounds()
    {
        var start = Clock.UtcNow.AddDays(3);
        var source = (await Store.GetSourceAsync(1))!;
        var sp = new ServiceCollection().AddKeyedSingleton<IContestSource>("codeforces", new StubContests(
            new ContestInfo("2101", "Round 1", start, start.AddHours(2), "https://codeforces.com/contests/2101", EventMode.Online))).BuildServiceProvider();
        var importer = new KeyedContestImporter(sp, NullLogger<KeyedContestImporter>.Instance);

        Assert.Equal(1, await importer.ImportAsync(source, Store, default));
        Assert.Equal(0, await importer.ImportAsync(source, Store, default));

        var moved = new ServiceCollection().AddKeyedSingleton<IContestSource>("codeforces", new StubContests(
            new ContestInfo("2101", "Round 1", start.AddDays(1), start.AddDays(1).AddHours(2), "u", EventMode.Online))).BuildServiceProvider();
        await new KeyedContestImporter(moved, NullLogger<KeyedContestImporter>.Instance).ImportAsync(source, Store, default);

        var e = (await Store.FindByExternalIdAsync(1, "2101"))!;
        Assert.Equal(start.AddDays(1), e.StartUtc);
        Assert.Equal(EventStatus.Published, e.Status);
    }

    [Fact]
    public async Task Organizer_drafts_go_through_the_moderation_queue()
    {
        var create = new CreateEventHandler(Store);
        var r = await create.HandleAsync(new CreateEventCommand(9, false, "Club night", "", 3, EventMode.Onsite, "Training",
            "2027-01-10T18:00", 120, "INSAT", "Tunis", null));
        Assert.True(r.IsSuccess);

        var moderation = new DraftEventsModerationSource(Store);
        var item = Assert.Single(await moderation.GetPendingAsync());
        await moderation.ResolveAsync(item.Id, new ModerationDecision(true, null));

        Assert.Empty(await moderation.GetPendingAsync());
        Assert.Equal(EventStatus.Published, (await Store.GetEventAsync(r.Value))!.Status);
    }

    [Fact]
    public async Task Invalid_events_are_refused_with_every_reason()
    {
        var r = await new CreateEventHandler(Store).HandleAsync(new CreateEventCommand(9, true, "", null, 99, EventMode.Onsite, null,
            "not a date", 5, null, null, "javascript:alert(1)"));

        Assert.True(r.IsFailure);
        Assert.Equal(6, r.Error.Message.Split('\n').Length);
    }

    [Fact]
    public void Start_time_is_read_as_Tunis_time()
    {
        CreateEventHandler.Validate(new CreateEventCommand(1, true, "t", null, 1, EventMode.Online, null, "2027-01-10T18:00", 60, null, null, null), out var utc);
        Assert.Equal(new DateTime(2027, 1, 10, 17, 0, 0), utc);
    }
}

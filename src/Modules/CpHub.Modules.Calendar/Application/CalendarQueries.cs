using System.Globalization;
using CpHub.Contracts;
using CpHub.Infrastructure.Shared.Time;
using CpHub.Modules.Calendar.Domain;
using CpHub.Modules.Calendar.Web.ViewModels;
using CpHub.SharedKernel;

namespace CpHub.Modules.Calendar.Application;

internal sealed record GetCalendarPageQuery(int? UserId, int? Year, int? Month, CalendarTab Tab, DateOnly? Selected, IReadOnlyCollection<int> SourceIds, bool CanCreate);

/// <summary>Builds the month grid, the source filter and the selected day's list (spec board 5, 8.5).</summary>
internal sealed class GetCalendarPageHandler(ICalendarStore store, IClock clock)
{
    public async Task<CalendarPageVm> HandleAsync(GetCalendarPageQuery q, CancellationToken ct = default)
    {
        var today = clock.TunisToday;
        var selected = q.Selected ?? (q.Year is int y0 && q.Month is int m0 && (y0 != today.Year || m0 != today.Month) ? new DateOnly(y0, m0, 1) : today);
        var year = Math.Clamp(q.Year ?? selected.Year, 2000, 2100);
        var month = Math.Clamp(q.Month ?? selected.Month, 1, 12);
        if (selected.Year != year || selected.Month != month)
            selected = new DateOnly(year, month, 1);

        var sources = await store.SourcesAsync(ct);
        var validSourceIds = q.SourceIds.Where(id => sources.Any(s => s.Id == id)).Distinct().ToList();
        var followed = q.UserId is int uid ? await store.FollowedSourceIdsAsync(uid, ct) : [];
        var registrations = q.UserId is int uid2 ? await store.RegistrationsAsync(uid2, ct) : [];
        var registeredIds = registrations.Select(r => r.EventId).ToHashSet();

        // Grid: Monday-first weeks covering the month, in Tunis days.
        var first = new DateOnly(year, month, 1);
        var gridStart = first.AddDays(-(((int)first.DayOfWeek + 6) % 7));
        var last = first.AddMonths(1).AddDays(-1);
        var gridEnd = last.AddDays(6 - (((int)last.DayOfWeek + 6) % 7));

        var spec = EventSpec.Published()
            .And(EventSpec.Between(ToUtc(gridStart), ToUtc(gridEnd.AddDays(1))))
            .And(q.Tab switch
            {
                CalendarTab.Online => EventSpec.Mode(EventMode.Online),
                CalendarTab.Onsite => EventSpec.Mode(EventMode.Onsite),
                CalendarTab.Mine => EventSpec.FollowedBy(followed.ToList(), registeredIds.ToList()),
                _ => EventSpec.Any()
            })
            .And(EventSpec.FromSources(validSourceIds));
        var events = await store.EventsAsync(spec.ToExpression(), ct);

        var days = new List<DayCellVm>();
        for (var d = gridStart; d <= gridEnd; d = d.AddDays(1))
        {
            var onDay = events.Where(e => OccursOn(e, d)).ToList();
            days.Add(new DayCellVm(d, d.Month == month, d == today,
                onDay.Any(e => e.Mode == EventMode.Online), onDay.Any(e => e.Mode == EventMode.Onsite),
                onDay.Any(e => registeredIds.Contains(e.Id)), d == selected,
                CalendarUrls.Page(year, month, q.Tab, d, validSourceIds)));
        }

        var sourceNames = sources.ToDictionary(s => s.Id, s => s.Name);
        var dayEvents = new List<EventRowVm>();
        foreach (var e in events.Where(e => OccursOn(e, selected)))
        {
            var reg = registrations.FirstOrDefault(r => r.EventId == e.Id);
            string? reminderText = null;
            if (reg is not null)
            {
                var pending = (await store.RemindersAsync(reg.Id, ct)).Where(r => r.SentAt is null).ToList();
                reminderText = pending.Count == 0 ? "Going" : $"Going · reminder {TunisFormat.Time(pending[0].RemindAtUtc)}";
            }
            var state = reg is not null ? RegistrationState.Going : e.EndUtc < clock.UtcNow ? RegistrationState.Closed : RegistrationState.None;
            dayEvents.Add(new EventRowVm(e.Id, TunisFormat.Time(e.StartUtc), e.Title, sourceNames.GetValueOrDefault(e.SourceId, "?"),
                Place(e), e.Mode, state, reminderText, CalendarUrls.Event(e.Id)));
        }

        var options = sources.Select(s => (s, new SourceOptionVm(s.Id, s.Name, validSourceIds.Contains(s.Id), followed.Contains(s.Id)))).ToList();
        var self = CalendarUrls.Page(year, month, q.Tab, selected, validSourceIds);
        var filters = new SourceFilterVm(
            options.Where(o => o.s.IsWebsite).Select(o => o.Item2).ToList(),
            options.Where(o => !o.s.IsWebsite).Select(o => o.Item2).ToList(),
            "/calendar", year, month, q.Tab, selected, self);

        var prev = first.AddMonths(-1);
        var next = first.AddMonths(1);
        var tabs = new[] { (CalendarTab.All, "All"), (CalendarTab.Online, "Online"), (CalendarTab.Onsite, "Onsite"), (CalendarTab.Mine, "My calendar") }
            .Where(t => t.Item1 != CalendarTab.Mine || q.UserId is not null)
            .Select(t => new CalendarTabLinkVm(t.Item1, t.Item2, CalendarUrls.Page(year, month, t.Item1, selected, validSourceIds), t.Item1 == q.Tab))
            .ToList();

        return new CalendarPageVm(year, month, q.Tab, days, filters, selected, dayEvents,
            first.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
            CalendarUrls.Page(prev.Year, prev.Month, q.Tab, prev, validSourceIds),
            CalendarUrls.Page(next.Year, next.Month, q.Tab, next, validSourceIds),
            CalendarUrls.Page(today.Year, today.Month, q.Tab, today, validSourceIds),
            tabs, q.CanCreate);
    }

    internal static DateTime ToUtc(DateOnly tunisDay) => SystemClock.FromTunis(tunisDay.ToDateTime(TimeOnly.MinValue));

    /// <summary>An event belongs to every Tunis day it touches (a 2-day onsite contest shows on both).</summary>
    internal static bool OccursOn(CalendarEvent e, DateOnly day) => e.StartUtc < ToUtc(day.AddDays(1)) && e.EndUtc >= ToUtc(day);

    internal static string? Place(CalendarEvent e)
        => e.Mode == EventMode.Online ? "Online" : string.Join(", ", new[] { e.Location, e.City }.Where(s => !string.IsNullOrWhiteSpace(s)));
}

internal sealed record GetEventDetailsQuery(int EventId, int? UserId, bool CanModerate);

internal sealed class GetEventDetailsHandler(ICalendarStore store, IClock clock, Microsoft.Extensions.Options.IOptions<CalendarOptions> options)
{
    public async Task<Result<EventDetailsVm>> HandleAsync(GetEventDetailsQuery q, CancellationToken ct = default)
    {
        var e = await store.GetEventAsync(q.EventId, ct);
        if (e is null || (e.Status != EventStatus.Published && !q.CanModerate))
            return Result.Failure<EventDetailsVm>(CalendarErrors.EventNotFound);

        var source = await store.GetSourceAsync(e.SourceId, ct);
        var reg = q.UserId is int uid ? await store.GetRegistrationAsync(uid, e.Id, ct) : null;
        var reminders = reg is null ? [] : await store.RemindersAsync(reg.Id, ct);
        var active = reminders.Where(r => r.SentAt is null).Select(r => TunisFormat.When(r.RemindAtUtc)).ToList();
        var state = reg is not null ? RegistrationState.Going : e.EndUtc < clock.UtcNow ? RegistrationState.Closed : RegistrationState.None;

        var defaults = options.Value.DefaultReminders.ToHashSet();
        var reminderOptions = ReminderOffsets.All.Select(kv => new ReminderOptionVm(kv.Key, kv.Value.Label, defaults.Contains(kv.Key))).ToList();
        var day = DateOnly.FromDateTime(TunisFormat.Local(e.StartUtc));

        return Result.Success(new EventDetailsVm(e.Id, e.Title, e.Description, source?.Name ?? "?", e.Mode, e.Format,
            TunisFormat.When(e.StartUtc), TunisFormat.Duration(e.EndUtc - e.StartUtc), GetCalendarPageHandler.Place(e), e.RegistrationUrl,
            state, reminderOptions, active, e.Status.ToString(), q.CanModerate,
            CalendarUrls.Page(day.Year, day.Month, CalendarTab.All, day, [])));
    }
}

/// <summary>The next contest for a user: one they are going to first, else from followed sources, else any (widget).</summary>
internal sealed class NextContestQuery(ICalendarStore store, IClock clock)
{
    public async Task<NextContestVm?> HandleAsync(int? userId, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var upcoming = await store.EventsAsync(EventSpec.Published().And(new EventSpec(e => e.StartUtc > now)).ToExpression(), ct);
        if (upcoming.Count == 0)
            return null;

        var registered = userId is int uid ? (await store.RegistrationsAsync(uid, ct)).Select(r => r.EventId).ToHashSet() : [];
        var followed = userId is int uid2 ? (await store.FollowedSourceIdsAsync(uid2, ct)).ToHashSet() : [];
        var pick = upcoming.FirstOrDefault(e => registered.Contains(e.Id))
                   ?? upcoming.FirstOrDefault(e => followed.Contains(e.SourceId))
                   ?? upcoming[0];
        var source = await store.GetSourceAsync(pick.SourceId, ct);
        return new NextContestVm(pick.Id, pick.Title, TunisFormat.When(pick.StartUtc), TunisFormat.Countdown(pick.StartUtc, now),
            source?.Name ?? "?", pick.Mode, registered.Contains(pick.Id), CalendarUrls.Event(pick.Id));
    }
}

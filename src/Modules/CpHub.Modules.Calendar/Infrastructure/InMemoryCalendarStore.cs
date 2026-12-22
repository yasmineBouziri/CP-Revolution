using System.Linq.Expressions;
using CpHub.Modules.Calendar.Application;
using CpHub.Modules.Calendar.Domain;

namespace CpHub.Modules.Calendar.Infrastructure;

/// <summary>Singleton development store with the constraints of spec 7.9 (unique (SourceId, ExternalId), one registration per user and event).</summary>
internal sealed class InMemoryCalendarStore : ICalendarStore
{
    private readonly object _gate = new();
    private readonly List<EventSource> _sources = [];
    private readonly List<CalendarEvent> _events = [];
    private readonly HashSet<Follow> _follows = [];
    private readonly List<Registration> _registrations = [];
    private readonly List<Reminder> _reminders = [];
    private int _eventId = 1, _registrationId = 1, _reminderId = 1;

    internal void AddSource(EventSource source) { lock (_gate) _sources.Add(source); }

    public Task<IReadOnlyList<EventSource>> SourcesAsync(CancellationToken ct = default)
    {
        lock (_gate) return Task.FromResult<IReadOnlyList<EventSource>>(_sources.OrderBy(s => s.Name).ToList());
    }

    public Task<EventSource?> GetSourceAsync(int id, CancellationToken ct = default)
    {
        lock (_gate) return Task.FromResult(_sources.FirstOrDefault(s => s.Id == id));
    }

    public Task<IReadOnlyList<CalendarEvent>> EventsAsync(Expression<Func<CalendarEvent, bool>> filter, CancellationToken ct = default)
    {
        var predicate = filter.Compile();
        lock (_gate) return Task.FromResult<IReadOnlyList<CalendarEvent>>(_events.Where(predicate).OrderBy(e => e.StartUtc).ToList());
    }

    public Task<CalendarEvent?> GetEventAsync(int id, CancellationToken ct = default)
    {
        lock (_gate) return Task.FromResult(_events.FirstOrDefault(e => e.Id == id));
    }

    public Task<CalendarEvent?> FindByExternalIdAsync(int sourceId, string externalId, CancellationToken ct = default)
    {
        lock (_gate) return Task.FromResult(_events.FirstOrDefault(e => e.SourceId == sourceId && e.ExternalId == externalId));
    }

    public Task<CalendarEvent> AddEventAsync(Func<int, CalendarEvent> create, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var e = create(_eventId++);
            if (e.ExternalId is not null && _events.Any(x => x.SourceId == e.SourceId && x.ExternalId == e.ExternalId))
                throw new InvalidOperationException("Duplicate (SourceId, ExternalId)");
            _events.Add(e);
            return Task.FromResult(e);
        }
    }

    public Task UpdateEventAsync(CalendarEvent e, CancellationToken ct = default) => Task.CompletedTask; // same instance

    public Task<IReadOnlyList<int>> FollowedSourceIdsAsync(int userId, CancellationToken ct = default)
    {
        lock (_gate) return Task.FromResult<IReadOnlyList<int>>(_follows.Where(f => f.UserId == userId).Select(f => f.SourceId).ToList());
    }

    public Task<bool> ToggleFollowAsync(int userId, int sourceId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var f = new Follow(userId, sourceId);
            if (_follows.Remove(f))
                return Task.FromResult(false);
            _follows.Add(f);
            return Task.FromResult(true);
        }
    }

    public Task<Registration?> GetRegistrationAsync(int userId, int eventId, CancellationToken ct = default)
    {
        lock (_gate) return Task.FromResult(_registrations.FirstOrDefault(r => r.UserId == userId && r.EventId == eventId));
    }

    public Task<IReadOnlyList<Registration>> RegistrationsAsync(int userId, CancellationToken ct = default)
    {
        lock (_gate) return Task.FromResult<IReadOnlyList<Registration>>(_registrations.Where(r => r.UserId == userId).ToList());
    }

    public Task<Registration> AddRegistrationAsync(int userId, int eventId, DateTime atUtc, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var existing = _registrations.FirstOrDefault(r => r.UserId == userId && r.EventId == eventId);
            if (existing is not null)
                return Task.FromResult(existing);
            var r = new Registration { Id = _registrationId++, UserId = userId, EventId = eventId, RegisteredAt = atUtc };
            _registrations.Add(r);
            return Task.FromResult(r);
        }
    }

    public Task RemoveRegistrationAsync(int registrationId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            _registrations.RemoveAll(r => r.Id == registrationId);
            _reminders.RemoveAll(r => r.RegistrationId == registrationId);
        }
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Reminder>> RemindersAsync(int registrationId, CancellationToken ct = default)
    {
        lock (_gate) return Task.FromResult<IReadOnlyList<Reminder>>(_reminders.Where(r => r.RegistrationId == registrationId).OrderBy(r => r.RemindAtUtc).ToList());
    }

    public Task AddReminderAsync(int registrationId, DateTime remindAtUtc, CancellationToken ct = default)
    {
        lock (_gate)
            if (!_reminders.Any(r => r.RegistrationId == registrationId && r.RemindAtUtc == remindAtUtc))
                _reminders.Add(new Reminder { Id = _reminderId++, RegistrationId = registrationId, RemindAtUtc = remindAtUtc });
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<(Reminder Reminder, Registration Registration)>> DueRemindersAsync(DateTime nowUtc, CancellationToken ct = default)
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<(Reminder, Registration)>>(_reminders
                .Where(r => r.SentAt is null && r.RemindAtUtc <= nowUtc)
                .Join(_registrations, r => r.RegistrationId, g => g.Id, (r, g) => (r, g))
                .ToList());
    }

    public Task MarkReminderSentAsync(int reminderId, DateTime atUtc, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var r = _reminders.FirstOrDefault(x => x.Id == reminderId);
            if (r is not null) r.SentAt = atUtc;
        }
        return Task.CompletedTask;
    }
}

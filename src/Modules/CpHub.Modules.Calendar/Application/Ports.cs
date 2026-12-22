using System.Linq.Expressions;
using CpHub.Modules.Calendar.Domain;

namespace CpHub.Modules.Calendar.Application;

/// <summary>Calendar data (cal_* tables). In memory now; EF Core CalendarDbContext later, same interface.</summary>
internal interface ICalendarStore
{
    Task<IReadOnlyList<EventSource>> SourcesAsync(CancellationToken ct = default);
    Task<EventSource?> GetSourceAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<CalendarEvent>> EventsAsync(Expression<Func<CalendarEvent, bool>> filter, CancellationToken ct = default);
    Task<CalendarEvent?> GetEventAsync(int id, CancellationToken ct = default);
    Task<CalendarEvent?> FindByExternalIdAsync(int sourceId, string externalId, CancellationToken ct = default);
    /// <summary>Adds an event and gives it an id. <paramref name="create"/> receives the new id.</summary>
    Task<CalendarEvent> AddEventAsync(Func<int, CalendarEvent> create, CancellationToken ct = default);
    Task UpdateEventAsync(CalendarEvent e, CancellationToken ct = default);

    Task<IReadOnlyList<int>> FollowedSourceIdsAsync(int userId, CancellationToken ct = default);
    Task<bool> ToggleFollowAsync(int userId, int sourceId, CancellationToken ct = default); // true = now following

    Task<Registration?> GetRegistrationAsync(int userId, int eventId, CancellationToken ct = default);
    Task<IReadOnlyList<Registration>> RegistrationsAsync(int userId, CancellationToken ct = default);
    Task<Registration> AddRegistrationAsync(int userId, int eventId, DateTime atUtc, CancellationToken ct = default);
    Task RemoveRegistrationAsync(int registrationId, CancellationToken ct = default);

    Task<IReadOnlyList<Reminder>> RemindersAsync(int registrationId, CancellationToken ct = default);
    Task AddReminderAsync(int registrationId, DateTime remindAtUtc, CancellationToken ct = default);
    Task<IReadOnlyList<(Reminder Reminder, Registration Registration)>> DueRemindersAsync(DateTime nowUtc, CancellationToken ct = default);
    Task MarkReminderSentAsync(int reminderId, DateTime atUtc, CancellationToken ct = default);
}

public sealed class CalendarOptions
{
    public const string Section = "Modules:Calendar";

    public int ImportIntervalMinutes { get; set; } = 360;
    public int ReminderCheckSeconds { get; set; } = 60;
    public string[] DefaultReminders { get; set; } = ["1h"];
    /// <summary>Dev only: fill sources and a few events at startup.</summary>
    public bool SeedDemo { get; set; }
}

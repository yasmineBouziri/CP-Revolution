using CpHub.Contracts;
using CpHub.Modules.Calendar.Application;
using CpHub.Modules.Calendar.Web.ViewModels;
using CpHub.SharedKernel;

namespace CpHub.Modules.Calendar.Web;

/// <summary>Public door from the controller and ViewComponent to the internal use cases (Judge module pattern).</summary>
public interface ICalendarPages
{
    Task<CalendarPageVm> MonthAsync(int? userId, int? year, int? month, CalendarTab tab, DateOnly? selected, IReadOnlyCollection<int> sourceIds, bool canCreate, CancellationToken ct = default);
    Task<Result<EventDetailsVm>> EventAsync(int eventId, int? userId, bool canModerate, CancellationToken ct = default);
    Task<Result> RegisterAsync(int userId, int eventId, IReadOnlyCollection<string> reminderKeys, CancellationToken ct = default);
    Task UnregisterAsync(int userId, int eventId, CancellationToken ct = default);
    Task<Result<bool>> ToggleFollowAsync(int userId, int sourceId, CancellationToken ct = default);
    Task<EventFormVm> NewEventFormAsync(bool publishesDirectly, CancellationToken ct = default);
    Task<Result<int>> CreateEventAsync(int userId, bool publishDirectly, EventFormInput input, CancellationToken ct = default);
    Task<EventFormVm> InvalidFormAsync(EventFormInput input, bool publishesDirectly, IReadOnlyList<string> errors, CancellationToken ct = default);
    Task<NextContestVm?> NextContestAsync(int? userId, CancellationToken ct = default);
}

/// <summary>Posted fields of the new-event form.</summary>
public sealed record EventFormInput(string? Title, string? Description, int SourceId, EventMode Mode, string? Format,
    string? StartLocal, int DurationMinutes, string? Location, string? City, string? RegistrationUrl);

internal sealed class CalendarPages(
    GetCalendarPageHandler month,
    GetEventDetailsHandler details,
    RegisterHandler register,
    UnregisterHandler unregister,
    ToggleFollowHandler follow,
    CreateEventHandler create,
    NextContestQuery next,
    ICalendarStore store) : ICalendarPages
{
    public Task<CalendarPageVm> MonthAsync(int? userId, int? year, int? m, CalendarTab tab, DateOnly? selected, IReadOnlyCollection<int> sourceIds, bool canCreate, CancellationToken ct = default)
        => month.HandleAsync(new GetCalendarPageQuery(userId, year, m, tab, selected, sourceIds, canCreate), ct);

    public Task<Result<EventDetailsVm>> EventAsync(int eventId, int? userId, bool canModerate, CancellationToken ct = default)
        => details.HandleAsync(new GetEventDetailsQuery(eventId, userId, canModerate), ct);

    public Task<Result> RegisterAsync(int userId, int eventId, IReadOnlyCollection<string> reminderKeys, CancellationToken ct = default)
        => register.HandleAsync(new RegisterCommand(userId, eventId, reminderKeys), ct);

    public Task UnregisterAsync(int userId, int eventId, CancellationToken ct = default) => unregister.HandleAsync(new UnregisterCommand(userId, eventId), ct);

    public Task<Result<bool>> ToggleFollowAsync(int userId, int sourceId, CancellationToken ct = default) => follow.HandleAsync(new ToggleFollowCommand(userId, sourceId), ct);

    public async Task<EventFormVm> NewEventFormAsync(bool publishesDirectly, CancellationToken ct = default)
        => new(string.Empty, string.Empty, 0, EventMode.Onsite, "ICPC", string.Empty, 300, null, null, null, await SourcesAsync(ct), [], publishesDirectly);

    public async Task<EventFormVm> InvalidFormAsync(EventFormInput i, bool publishesDirectly, IReadOnlyList<string> errors, CancellationToken ct = default)
        => new(i.Title ?? "", i.Description ?? "", i.SourceId, i.Mode, i.Format ?? "", i.StartLocal ?? "", i.DurationMinutes,
            i.Location, i.City, i.RegistrationUrl, await SourcesAsync(ct), errors, publishesDirectly);

    public Task<Result<int>> CreateEventAsync(int userId, bool publishDirectly, EventFormInput i, CancellationToken ct = default)
        => create.HandleAsync(new CreateEventCommand(userId, publishDirectly, i.Title, i.Description, i.SourceId, i.Mode, i.Format,
            i.StartLocal, i.DurationMinutes, i.Location, i.City, i.RegistrationUrl), ct);

    public Task<NextContestVm?> NextContestAsync(int? userId, CancellationToken ct = default) => next.HandleAsync(userId, ct);

    private async Task<IReadOnlyList<SourceChoiceVm>> SourcesAsync(CancellationToken ct)
        => (await store.SourcesAsync(ct)).Select(s => new SourceChoiceVm(s.Id, s.Name)).ToList();
}

using System.Globalization;
using CpHub.Contracts;
using CpHub.Infrastructure.Shared.Time;
using CpHub.Modules.Calendar.Domain;
using CpHub.Modules.Calendar.Web.ViewModels;
using CpHub.SharedKernel;

namespace CpHub.Modules.Calendar.Application;

internal static class CalendarErrors
{
    public static readonly Error EventNotFound = new("Calendar.EventNotFound", "This event does not exist.");
    public static readonly Error EventOver = new("Calendar.EventOver", "This event is already over.");
    public static readonly Error SourceNotFound = new("Calendar.SourceNotFound", "Unknown source.");
}

internal sealed record RegisterCommand(int UserId, int EventId, IReadOnlyCollection<string> ReminderKeys);

/// <summary>"Going": registration + reminders at the chosen offsets (only those still in the future), then RegistrationCreated.</summary>
internal sealed class RegisterHandler(ICalendarStore store, IClock clock, IEventBus bus)
{
    public async Task<Result> HandleAsync(RegisterCommand c, CancellationToken ct = default)
    {
        var e = await store.GetEventAsync(c.EventId, ct);
        if (e is null || e.Status != EventStatus.Published)
            return Result.Failure(CalendarErrors.EventNotFound);
        if (e.EndUtc < clock.UtcNow)
            return Result.Failure(CalendarErrors.EventOver);

        var isNew = await store.GetRegistrationAsync(c.UserId, e.Id, ct) is null;
        var reg = await store.AddRegistrationAsync(c.UserId, e.Id, clock.UtcNow, ct);
        foreach (var key in c.ReminderKeys.Distinct())
        {
            if (!ReminderOffsets.All.TryGetValue(key, out var offset))
                continue; // unknown keys from the form are ignored
            var at = e.StartUtc - offset.Before;
            if (at > clock.UtcNow)
                await store.AddReminderAsync(reg.Id, at, ct);
        }

        if (isNew)
            await bus.PublishAsync(new RegistrationCreated(c.UserId, e.Id, e.StartUtc), ct);
        return Result.Success();
    }
}

internal sealed record UnregisterCommand(int UserId, int EventId);

internal sealed class UnregisterHandler(ICalendarStore store)
{
    public async Task HandleAsync(UnregisterCommand c, CancellationToken ct = default)
    {
        var reg = await store.GetRegistrationAsync(c.UserId, c.EventId, ct);
        if (reg is not null)
            await store.RemoveRegistrationAsync(reg.Id, ct); // its pending reminders go with it
    }
}

internal sealed record ToggleFollowCommand(int UserId, int SourceId);

internal sealed class ToggleFollowHandler(ICalendarStore store)
{
    public async Task<Result<bool>> HandleAsync(ToggleFollowCommand c, CancellationToken ct = default)
        => await store.GetSourceAsync(c.SourceId, ct) is null
            ? Result.Failure<bool>(CalendarErrors.SourceNotFound)
            : Result.Success(await store.ToggleFollowAsync(c.UserId, c.SourceId, ct));
}

internal sealed record CreateEventCommand(
    int UserId, bool PublishDirectly, string? Title, string? Description, int SourceId, EventMode Mode, string? Format,
    string? StartLocal, int DurationMinutes, string? Location, string? City, string? RegistrationUrl);

/// <summary>Admins publish directly; organizers create a Draft that goes to the moderation queue.</summary>
internal sealed class CreateEventHandler(ICalendarStore store)
{
    public async Task<Result<int>> HandleAsync(CreateEventCommand c, CancellationToken ct = default)
    {
        var errors = Validate(c, out var startUtc);
        if (await store.GetSourceAsync(c.SourceId, ct) is null)
            errors.Add("Choose a source.");
        if (errors.Count > 0)
            return Result.Failure<int>(new Error("Calendar.Invalid", string.Join("\n", errors)));

        var e = await store.AddEventAsync(id => new CalendarEvent
        {
            Id = id,
            SourceId = c.SourceId,
            Title = c.Title!.Trim(),
            Description = c.Description?.Trim() ?? string.Empty,
            Mode = c.Mode,
            Format = string.IsNullOrWhiteSpace(c.Format) ? "Contest" : c.Format.Trim(),
            StartUtc = startUtc,
            EndUtc = startUtc.AddMinutes(c.DurationMinutes),
            Location = c.Mode == EventMode.Onsite ? c.Location?.Trim() : null,
            City = c.Mode == EventMode.Onsite ? c.City?.Trim() : null,
            RegistrationUrl = c.RegistrationUrl?.Trim(),
            CreatedByUserId = c.UserId
        }, ct);
        if (c.PublishDirectly)
            e.Publish();
        await store.UpdateEventAsync(e, ct);
        return Result.Success(e.Id);
    }

    internal static List<string> Validate(CreateEventCommand c, out DateTime startUtc)
    {
        var errors = new List<string>();
        startUtc = default;
        if (string.IsNullOrWhiteSpace(c.Title) || c.Title.Trim().Length > 150)
            errors.Add("A title of 1 to 150 characters is required.");
        if (!DateTime.TryParseExact(c.StartLocal, ["yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
            errors.Add("A start date and time is required.");
        else
            startUtc = SystemClock.FromTunis(local);
        if (c.DurationMinutes is < 15 or > 60 * 24 * 14)
            errors.Add("Duration must be between 15 minutes and 14 days.");
        if (c.Mode == EventMode.Onsite && string.IsNullOrWhiteSpace(c.Location) && string.IsNullOrWhiteSpace(c.City))
            errors.Add("An onsite event needs a place or a city.");
        if (!string.IsNullOrWhiteSpace(c.RegistrationUrl) &&
            !(Uri.TryCreate(c.RegistrationUrl.Trim(), UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp)))
            errors.Add("The registration link must start with http:// or https://.");
        return errors;
    }
}

/// <summary>Draft events in the admin moderation queue (contract <see cref="IModerationSource"/>).</summary>
internal sealed class DraftEventsModerationSource(ICalendarStore store) : IModerationSource
{
    public string Name => "Calendar events";

    public async Task<IReadOnlyList<ModerationItem>> GetPendingAsync(CancellationToken ct = default)
        => (await store.EventsAsync(e => e.Status == EventStatus.Draft, ct))
            .Select(e => new ModerationItem(e.Id.ToString(CultureInfo.InvariantCulture), Name, e.Title,
                $"{e.Mode} · {TunisFormat.When(e.StartUtc)}", e.StartUtc))
            .ToList();

    public async Task ResolveAsync(string id, ModerationDecision decision, CancellationToken ct = default)
    {
        if (!int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var eventId) || await store.GetEventAsync(eventId, ct) is not { } e)
            return;
        var result = decision.Approve ? e.Publish() : e.Reject();
        if (result.IsSuccess)
            await store.UpdateEventAsync(e, ct);
    }
}

using CpHub.Contracts;
using CpHub.SharedKernel;

namespace CpHub.Modules.Calendar.Domain;

internal enum SourceType { Website, Club, Association, University }
internal enum EventStatus { Draft, Published, Cancelled }

/// <summary>Who publishes events (cal_sources). A source has one importer or none.</summary>
internal sealed class EventSource
{
    public required int Id { get; init; }
    public required SourceType Type { get; init; }
    public required string Name { get; init; }
    public required string Slug { get; init; }
    public string? WebsiteUrl { get; init; }
    public string? ImporterKey { get; init; }
    public int? OwnerUserId { get; init; }

    /// <summary>The source filter is split in two groups (spec board 5).</summary>
    public bool IsWebsite => Type == SourceType.Website;
}

/// <summary>A contest or event (cal_events). Mode and source type are independent, so both filters combine.</summary>
internal sealed class CalendarEvent
{
    public required int Id { get; init; }
    public required int SourceId { get; init; }
    public string? ExternalId { get; init; }
    public required string Title { get; set; }
    public string Description { get; set; } = string.Empty;
    public EventMode Mode { get; set; }
    public string Format { get; set; } = "Contest";
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
    public string? Location { get; set; }
    public string? City { get; set; }
    public string? RegistrationUrl { get; set; }
    public EventStatus Status { get; private set; } = EventStatus.Draft;
    public int? CreatedByUserId { get; init; }

    // State pattern, kept tiny: the only valid moves are here (spec 3.9).
    public Result Publish() => Move(EventStatus.Draft, EventStatus.Published);
    public Result Reject() => Move(EventStatus.Draft, EventStatus.Cancelled);
    public Result Cancel() => Status == EventStatus.Cancelled ? Fail() : Set(EventStatus.Cancelled);

    private Result Move(EventStatus from, EventStatus to) => Status == from ? Set(to) : Fail();
    private Result Set(EventStatus to) { Status = to; return Result.Success(); }
    private Result Fail() => Result.Failure(new Error("Calendar.InvalidStatus", $"An event that is {Status} cannot do that."));

    internal static CalendarEvent Published(CalendarEvent e) { e.Status = EventStatus.Published; return e; }
}

internal sealed record Follow(int UserId, int SourceId);

internal sealed class Registration
{
    public required int Id { get; init; }
    public required int UserId { get; init; }
    public required int EventId { get; init; }
    public DateTime RegisteredAt { get; init; }
}

internal sealed class Reminder
{
    public required int Id { get; init; }
    public required int RegistrationId { get; init; }
    public required DateTime RemindAtUtc { get; init; }
    public DateTime? SentAt { get; set; }
}

/// <summary>Reminder offsets a user can pick when registering (strategy-like table, spec 3.9).</summary>
internal static class ReminderOffsets
{
    public static readonly IReadOnlyDictionary<string, (TimeSpan Before, string Label)> All = new Dictionary<string, (TimeSpan, string)>
    {
        ["1d"] = (TimeSpan.FromDays(1), "1 day before"),
        ["3h"] = (TimeSpan.FromHours(3), "3 hours before"),
        ["1h"] = (TimeSpan.FromHours(1), "1 hour before"),
        ["15m"] = (TimeSpan.FromMinutes(15), "15 minutes before")
    };
}

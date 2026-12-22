using CpHub.SharedKernel;

namespace CpHub.Infrastructure.Shared.Time;

/// <summary>UTC for storage, Africa/Tunis for streak days and display (spec 3.5).</summary>
public sealed class SystemClock : IClock
{
    public static readonly TimeZoneInfo Tunis = ResolveTunis();

    public DateTime UtcNow => DateTime.UtcNow;

    public DateOnly TunisToday => DateOnly.FromDateTime(ToTunis(DateTime.UtcNow));

    public static DateTime ToTunis(DateTime utc)
        => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Tunis);

    public static DateTime FromTunis(DateTime tunisLocal)
        => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(tunisLocal, DateTimeKind.Unspecified), Tunis);

    private static TimeZoneInfo ResolveTunis()
    {
        foreach (var id in new[] { "Africa/Tunis", "W. Central Africa Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        // Tunisia has no daylight saving time: a fixed UTC+1 zone is a correct fallback.
        return TimeZoneInfo.CreateCustomTimeZone("Africa/Tunis", TimeSpan.FromHours(1), "Tunis", "Tunis");
    }
}

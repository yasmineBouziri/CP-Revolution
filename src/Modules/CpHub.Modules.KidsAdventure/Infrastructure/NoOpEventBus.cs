using CpHub.Contracts;
using CpHub.SharedKernel;

namespace CpHub.Modules.KidsAdventure.Infrastructure;

internal sealed class NoOpEventBus : IEventBus
{
    public Task PublishAsync<T>(T @event, CancellationToken ct = default) where T : IDomainEvent
        => Task.CompletedTask;
}

internal sealed class KidsSystemClock : IClock
{
    private static readonly TimeZoneInfo TunisTz = ResolveTunisTimeZone();

    public DateTime UtcNow => DateTime.UtcNow;

    public DateOnly TunisToday
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TunisTz));

    private static TimeZoneInfo ResolveTunisTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Africa/Tunis"); }
        catch (TimeZoneNotFoundException)
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById("W. Central Africa Standard Time"); }
            catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; }
        }
    }
}

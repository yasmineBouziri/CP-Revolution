using CpHub.Contracts;
using CpHub.SharedKernel;

namespace CpHub.Modules.Judge.Infrastructure;

/// <summary>
/// Fallback no-op event bus used until the shared Infrastructure event bus is wired up.
/// </summary>
internal sealed class NoOpEventBus : IEventBus
{
    public Task PublishAsync<T>(T @event, CancellationToken ct = default) where T : IDomainEvent
        => Task.CompletedTask;
}

/// <summary>
/// Fallback UTC / Africa/Tunis clock implementation.
/// </summary>
internal sealed class SystemClock : IClock
{
    private static readonly TimeZoneInfo TunisZone = ResolveTunisTimeZone();

    public DateTime UtcNow => DateTime.UtcNow;

    public DateOnly TunisToday
    {
        get
        {
            var tunisNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TunisZone);
            return DateOnly.FromDateTime(tunisNow);
        }
    }

    private static TimeZoneInfo ResolveTunisTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Africa/Tunis");
        }
        catch (TimeZoneNotFoundException)
        {
            // Windows timezone id fallback
            return TimeZoneInfo.FindSystemTimeZoneById("W. Central Africa Standard Time");
        }
    }
}

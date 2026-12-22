using CpHub.Contracts;
using CpHub.Infrastructure.Shared.Jobs;
using CpHub.Modules.Calendar.Domain;
using CpHub.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CpHub.Modules.Calendar.Application;

/// <summary>Every minute: send due reminders through INotificationService, then mark them sent (never twice).</summary>
internal sealed class ReminderJob(IOptions<CalendarOptions> options) : IBackgroundJob
{
    public string Name => "calendar.reminders";
    public TimeSpan Interval => TimeSpan.FromSeconds(Math.Max(15, options.Value.ReminderCheckSeconds));

    public async Task RunAsync(IServiceProvider services, CancellationToken ct)
        => await services.GetRequiredService<ReminderDispatcher>().DispatchAsync(ct);
}

internal sealed class ReminderDispatcher(ICalendarStore store, IClock clock, IServiceProvider services, ILogger<ReminderDispatcher> logger)
{
    public async Task<int> DispatchAsync(CancellationToken ct = default)
    {
        if (services.GetService(typeof(INotificationService)) is not INotificationService notifications)
            return 0; // Notifications module switched off: keep reminders for later

        var sent = 0;
        foreach (var (reminder, registration) in await store.DueRemindersAsync(clock.UtcNow, ct))
        {
            var e = await store.GetEventAsync(registration.EventId, ct);
            if (e is null || e.Status != EventStatus.Published || e.EndUtc < clock.UtcNow)
            {
                await store.MarkReminderSentAsync(reminder.Id, clock.UtcNow, ct); // nothing useful to say any more
                continue;
            }
            try
            {
                await notifications.SendAsync(new NotificationRequest(registration.UserId, "reminder",
                    $"{e.Title} {TunisFormat.Countdown(e.StartUtc, clock.UtcNow)}",
                    $"{TunisFormat.When(e.StartUtc)} · {GetCalendarPageHandler.Place(e)}", CalendarUrls.Event(e.Id)), ct);
                await store.MarkReminderSentAsync(reminder.Id, clock.UtcNow, ct);
                sent++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Reminder {ReminderId} failed; retried next run", reminder.Id);
            }
        }
        return sent;
    }
}

/// <summary>
/// Template method (spec 3.9): every importer runs fetch, map, save, log. A new site = a new IContestSource
/// registered with a key, plus a cal_sources row with that ImporterKey.
/// </summary>
internal abstract class ImportJobBase(ILogger logger)
{
    protected abstract Task<IReadOnlyList<ContestInfo>> FetchAsync(EventSource source, CancellationToken ct);

    protected virtual CalendarEvent Map(EventSource source, ContestInfo c, int id) => new()
    {
        Id = id, SourceId = source.Id, ExternalId = c.ExternalId, Title = c.Title, Mode = c.Mode, Format = "Online round",
        StartUtc = c.StartUtc, EndUtc = c.EndUtc, RegistrationUrl = c.Url, Description = $"Imported from {source.Name}."
    };

    public async Task<int> ImportAsync(EventSource source, ICalendarStore store, CancellationToken ct)
    {
        IReadOnlyList<ContestInfo> contests;
        try
        {
            contests = await FetchAsync(source, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Import from {Source} failed", source.Name);
            return 0;
        }

        var added = 0;
        foreach (var c in contests)
        {
            var existing = await store.FindByExternalIdAsync(source.Id, c.ExternalId, ct);
            if (existing is null)
            {
                var e = await store.AddEventAsync(id => Map(source, c, id), ct);
                e.Publish();
                await store.UpdateEventAsync(e, ct);
                added++;
            }
            else if (existing.StartUtc != c.StartUtc || existing.Title != c.Title)
            {
                existing.Title = c.Title; // the site moved or renamed the round
                existing.StartUtc = c.StartUtc;
                existing.EndUtc = c.EndUtc;
                await store.UpdateEventAsync(existing, ct);
            }
        }
        logger.LogInformation("Imported {Added} new events from {Source} ({Total} seen)", added, source.Name, contests.Count);
        return added;
    }
}

/// <summary>Imports through the IContestSource registered under the source's ImporterKey (Codeforces today).</summary>
internal sealed class KeyedContestImporter(IServiceProvider services, ILogger<KeyedContestImporter> logger) : ImportJobBase(logger)
{
    protected override Task<IReadOnlyList<ContestInfo>> FetchAsync(EventSource source, CancellationToken ct)
        => services.GetRequiredKeyedService<IContestSource>(source.ImporterKey!).GetUpcomingAsync(ct);
}

internal sealed class ContestImportJob(IOptions<CalendarOptions> options) : IBackgroundJob
{
    public string Name => "calendar.import";
    public TimeSpan Interval => TimeSpan.FromMinutes(Math.Max(15, options.Value.ImportIntervalMinutes));
    public TimeSpan InitialDelay => TimeSpan.FromSeconds(5);

    public async Task RunAsync(IServiceProvider services, CancellationToken ct)
    {
        var store = services.GetRequiredService<ICalendarStore>();
        var importer = services.GetRequiredService<KeyedContestImporter>();
        foreach (var source in (await store.SourcesAsync(ct)).Where(s => s.ImporterKey is not null))
        {
            if (services.GetKeyedService<IContestSource>(source.ImporterKey) is null)
                continue; // no adapter for this key yet (e.g. AtCoder is "later")
            await importer.ImportAsync(source, store, ct);
        }
    }
}

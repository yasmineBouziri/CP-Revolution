using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CpHub.Infrastructure.Shared.Jobs;

/// <summary>
/// A recurring background task (spec 3.7): Codeforces sync and import, reminders, streak repair...
/// Each run gets a fresh DI scope, so a job may use scoped services such as a DbContext.
/// </summary>
public interface IBackgroundJob
{
    string Name { get; }
    TimeSpan Interval { get; }
    /// <summary>Delay before the first run, so startup is not slowed down.</summary>
    TimeSpan InitialDelay => TimeSpan.FromSeconds(10);
    Task RunAsync(IServiceProvider scopedServices, CancellationToken ct);
}

/// <summary>Runs every registered <see cref="IBackgroundJob"/> on its own timer. A failing run is logged and retried next tick.</summary>
public sealed class BackgroundJobHost(
    IEnumerable<IBackgroundJob> jobs,
    IServiceScopeFactory scopes,
    ILogger<BackgroundJobHost> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
        => Task.WhenAll(jobs.Select(job => LoopAsync(job, stoppingToken)));

    private async Task LoopAsync(IBackgroundJob job, CancellationToken ct)
    {
        try
        {
            await Task.Delay(job.InitialDelay, ct);
            using var timer = new PeriodicTimer(job.Interval);
            do
            {
                await RunOnceAsync(job, scopes, logger, ct);
            }
            while (await timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // app is stopping
        }
    }

    /// <summary>One run of one job in its own scope. Public so tests and dev pages can trigger a job.</summary>
    public static async Task RunOnceAsync(IBackgroundJob job, IServiceScopeFactory scopes, ILogger logger, CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await job.RunAsync(scope.ServiceProvider, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Background job {Job} failed", job.Name);
        }
    }
}

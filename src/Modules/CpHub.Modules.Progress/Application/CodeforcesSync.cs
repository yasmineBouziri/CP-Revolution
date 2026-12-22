using CpHub.Contracts;
using CpHub.Infrastructure.Shared.Codeforces;
using CpHub.Infrastructure.Shared.Jobs;
using CpHub.Modules.Progress.Domain;
using CpHub.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CpHub.Modules.Progress.Application;

/// <summary>
/// Pulls accepted submissions of one verified account and records one activity per solved problem.
/// The key is the problem, so solving the same problem again (or syncing twice) never counts twice.
/// </summary>
internal sealed class CodeforcesSync(
    [FromKeyedServices(CodeforcesSubmissionSource.Key)] ISubmissionSource source,
    ActivityRecorder recorder,
    IProgressStore store,
    IClock clock,
    IOptions<ProgressOptions> options,
    ILogger<CodeforcesSync> logger)
{
    public async Task<int> SyncAsync(LinkedAccount account, CancellationToken ct = default)
    {
        if (!account.IsVerified)
            return 0;

        IReadOnlyList<ExternalSubmission> accepted;
        try
        {
            accepted = await source.GetAcceptedAsync(account.Handle, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            // The platform keeps working without sync (spec 11.1).
            logger.LogWarning(ex, "Codeforces sync failed for {Handle}", account.Handle);
            return 0;
        }

        var added = 0;
        foreach (var s in accepted.OrderBy(s => s.SubmittedAtUtc))
        {
            var key = $"cf:{account.Handle.ToLowerInvariant()}:{s.ProblemKey}";
            if (await recorder.RecordAtAsync(account.UserId, ActivityKinds.CodeforcesAccepted, key, options.Value.PointsCodeforcesAccepted, s.SubmittedAtUtc, ct))
                added++;
        }

        account.LastSyncedAt = clock.UtcNow;
        await store.UpdateAccountAsync(account, ct);
        return added;
    }
}

/// <summary>Background job: syncs every verified Codeforces account on a timer.</summary>
internal sealed class CodeforcesSyncJob(IOptions<ProgressOptions> options) : IBackgroundJob
{
    public string Name => "progress.codeforces-sync";
    public TimeSpan Interval => TimeSpan.FromMinutes(Math.Max(5, options.Value.SyncIntervalMinutes));
    public TimeSpan InitialDelay => TimeSpan.FromSeconds(30);

    public async Task RunAsync(IServiceProvider services, CancellationToken ct)
    {
        var store = services.GetRequiredService<IProgressStore>();
        var sync = services.GetRequiredService<CodeforcesSync>();
        foreach (var account in await store.VerifiedAccountsAsync(Platforms.Codeforces, ct))
            await sync.SyncAsync(account, ct);
    }
}

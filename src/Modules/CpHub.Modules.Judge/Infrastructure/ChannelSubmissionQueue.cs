using System.Threading.Channels;
using CpHub.Contracts;
using CpHub.Modules.Judge.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CpHub.Modules.Judge.Infrastructure;

internal sealed record QueuedSubmission(
    SubmissionWorkItem WorkItem,
    TaskCompletionSource<SubmissionResult> Completion,
    CancellationToken CancellationToken);

/// <summary>
/// Bounded channel queue processed one submission at a time by <see cref="JudgeWorker"/> (spec 8.3).
/// </summary>
internal sealed class ChannelSubmissionQueue : ISubmissionQueue
{
    private readonly Channel<QueuedSubmission> _channel = Channel.CreateBounded<QueuedSubmission>(
        new BoundedChannelOptions(64)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        });

    private int _pending;

    public int PendingCount => Volatile.Read(ref _pending);

    public ChannelReader<QueuedSubmission> Reader => _channel.Reader;

    public async Task<SubmissionResult> EnqueueAndWaitAsync(SubmissionWorkItem item, CancellationToken ct = default)
    {
        var tcs = new TaskCompletionSource<SubmissionResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        Interlocked.Increment(ref _pending);
        try
        {
            await _channel.Writer.WriteAsync(new QueuedSubmission(item, tcs, ct), ct);
            return await tcs.Task.WaitAsync(ct);
        }
        catch
        {
            Interlocked.Decrement(ref _pending);
            throw;
        }
    }

    public void MarkDequeued() => Interlocked.Decrement(ref _pending);
}

/// <summary>
/// Background worker running one queued judge submission at a time (spec 6.2 &amp; 8.3).
/// </summary>
internal sealed class JudgeWorker(
    ChannelSubmissionQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<JudgeWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var entry in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var pipeline = scope.ServiceProvider.GetRequiredService<SubmissionEvaluationPipeline>();
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, entry.CancellationToken);
                var result = await pipeline.ExecuteAsync(entry.WorkItem, linked.Token);
                entry.Completion.TrySetResult(result);
            }
            catch (OperationCanceledException) when (entry.CancellationToken.IsCancellationRequested)
            {
                entry.Completion.TrySetCanceled(entry.CancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "JudgeWorker failed evaluating submission {SubmissionId}", entry.WorkItem.Submission.Id);
                entry.Completion.TrySetException(ex);
            }
            finally
            {
                queue.MarkDequeued();
            }
        }
    }
}

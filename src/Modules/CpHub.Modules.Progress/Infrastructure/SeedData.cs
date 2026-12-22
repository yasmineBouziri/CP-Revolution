using CpHub.Modules.Progress.Application;
using CpHub.Modules.Progress.Domain;
using CpHub.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace CpHub.Modules.Progress.Infrastructure;

/// <summary>Demo data (spec 7.9): some platform activity over the last weeks for the dev user, so the heatmap and streak show something.</summary>
internal sealed class SeedData(IServiceScopeFactory scopes, IOptions<ProgressOptions> options, IClock clock) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        if (options.Value.SeedDemoUserId is not int userId)
            return;

        await using var scope = scopes.CreateAsyncScope();
        var recorder = scope.ServiceProvider.GetRequiredService<ActivityRecorder>();
        var now = clock.UtcNow;
        var random = new Random(42); // deterministic
        for (var day = 60; day >= 0; day--)
        {
            if (day > 5 && random.Next(3) == 0)
                continue; // gaps in the past, an unbroken run over the last 6 days
            for (var i = 0; i < random.Next(1, 4); i++)
                await recorder.RecordAtAsync(userId, ActivityKinds.LessonCompleted, $"seed:{day}:{i}", options.Value.PointsLessonCompleted,
                    now.AddDays(-day).AddMinutes(-i), ct);
        }

        // two other members so the weekly ranking has a list
        await recorder.RecordAtAsync(2, ActivityKinds.ProblemSolved, "seed:u2:1", 30, now.AddDays(-1), ct);
        await recorder.RecordAtAsync(3, ActivityKinds.ProblemSolved, "seed:u3:1", 20, now.AddDays(-2), ct);
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}

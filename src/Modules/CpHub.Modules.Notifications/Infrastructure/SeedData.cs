using CpHub.Contracts;
using CpHub.Modules.Notifications.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace CpHub.Modules.Notifications.Infrastructure;

/// <summary>Demo data (spec 7.9): a few notifications for the dev user so the bell page is not empty.</summary>
internal sealed class SeedData(IServiceScopeFactory scopes, IOptions<NotificationsOptions> options) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        if (options.Value.SeedDemoUserId is not int userId)
            return;

        await using var scope = scopes.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<INotificationStore>();
        if (await store.UnreadCountAsync(userId, ct) > 0)
            return;

        var service = scope.ServiceProvider.GetRequiredService<INotificationService>();
        await service.SendAsync(new NotificationRequest(userId, "welcome", "Welcome to CP Hub", "Take the placement test to get your personal notebook.", "/placement"), ct);
        await service.SendAsync(new NotificationRequest(userId, "answer-accepted", "Your answer was accepted", "Your answer about binary search is now pinned.", "/community"), ct);
        await service.SendAsync(new NotificationRequest(userId, "reminder", "Codeforces Round starts in 1 hour", "Codeforces Round (Div. 2) - 15:00 Tunis time", "/calendar"), ct);
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}

using System.Collections.Concurrent;
using CpHub.Modules.Notifications.Application;
using CpHub.Modules.Notifications.Domain;
using CpHub.SharedKernel;
using Microsoft.Extensions.Options;

namespace CpHub.Modules.Notifications.Infrastructure;

/// <summary>
/// Development store, registered as a singleton. Applies the same 90-day retention the MongoDB TTL index will.
/// </summary>
internal sealed class InMemoryNotificationStore(IClock clock, IOptions<NotificationsOptions> options) : INotificationStore
{
    private readonly ConcurrentDictionary<int, List<Notification>> _byUser = new();

    public Task AddAsync(Notification notification, CancellationToken ct = default)
    {
        var list = _byUser.GetOrAdd(notification.UserId, _ => []);
        var cutoff = clock.UtcNow.AddDays(-options.Value.RetentionDays);
        lock (list)
        {
            list.RemoveAll(n => n.CreatedAtUtc < cutoff);
            list.Add(notification);
        }
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Notification>> ListAsync(int userId, int max, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<Notification>>(Snapshot(userId).OrderByDescending(n => n.CreatedAtUtc).Take(max).ToList());

    public Task<int> UnreadCountAsync(int userId, CancellationToken ct = default)
        => Task.FromResult(Snapshot(userId).Count(n => !n.IsRead));

    public Task<bool> MarkReadAsync(int userId, string id, CancellationToken ct = default)
    {
        var n = Snapshot(userId).FirstOrDefault(x => x.Id == id);
        n?.MarkRead();
        return Task.FromResult(n is not null);
    }

    public Task MarkAllReadAsync(int userId, CancellationToken ct = default)
    {
        foreach (var n in Snapshot(userId))
            n.MarkRead();
        return Task.CompletedTask;
    }

    private List<Notification> Snapshot(int userId)
    {
        if (!_byUser.TryGetValue(userId, out var list))
            return [];
        lock (list)
            return [.. list];
    }
}

internal sealed class InMemoryNotificationSettingsStore : INotificationSettingsStore
{
    private readonly ConcurrentDictionary<int, NotificationSettings> _settings = new();

    public Task<NotificationSettings> GetAsync(int userId, CancellationToken ct = default)
        => Task.FromResult(_settings.TryGetValue(userId, out var s) ? s : new NotificationSettings { UserId = userId });

    public Task SaveAsync(NotificationSettings settings, CancellationToken ct = default)
    {
        _settings[settings.UserId] = settings;
        return Task.CompletedTask;
    }
}

/// <summary>Until Identity exposes e-mail addresses through a contract, only the dev override is known.</summary>
internal sealed class ConfiguredRecipientAddressResolver(IOptions<NotificationsOptions> options) : IRecipientAddressResolver
{
    public Task<string?> GetEmailAsync(int userId, CancellationToken ct = default)
        => Task.FromResult(string.IsNullOrWhiteSpace(options.Value.DevEmailOverride) ? null : options.Value.DevEmailOverride);
}

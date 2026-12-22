using CpHub.Modules.Notifications.Domain;

namespace CpHub.Modules.Notifications.Application;

/// <summary>Where notifications live. In memory now; a MongoDB store (TTL index) replaces it without touching callers.</summary>
internal interface INotificationStore
{
    Task AddAsync(Notification notification, CancellationToken ct = default);
    Task<IReadOnlyList<Notification>> ListAsync(int userId, int max, CancellationToken ct = default);
    Task<int> UnreadCountAsync(int userId, CancellationToken ct = default);
    Task<bool> MarkReadAsync(int userId, string id, CancellationToken ct = default);
    Task MarkAllReadAsync(int userId, CancellationToken ct = default);
}

internal interface INotificationSettingsStore
{
    Task<NotificationSettings> GetAsync(int userId, CancellationToken ct = default);
    Task SaveAsync(NotificationSettings settings, CancellationToken ct = default);
}

/// <summary>
/// Finds the e-mail address of a user. No contract exposes e-mail addresses yet (proposal: an additive
/// Identity contract), so the default implementation returns null and e-mail is skipped and logged.
/// </summary>
internal interface IRecipientAddressResolver
{
    Task<string?> GetEmailAsync(int userId, CancellationToken ct = default);
}

public sealed class NotificationsOptions
{
    public const string Section = "Modules:Notifications";

    public int RetentionDays { get; set; } = 90;
    public int InboxSize { get; set; } = 50;
    /// <summary>Dev only: send every e-mail to this address (e.g. a Mailpit inbox).</summary>
    public string? DevEmailOverride { get; set; }
    /// <summary>Dev only: seed a few notifications for this user id at startup.</summary>
    public int? SeedDemoUserId { get; set; }
}

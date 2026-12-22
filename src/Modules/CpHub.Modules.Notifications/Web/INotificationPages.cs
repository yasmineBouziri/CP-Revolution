using CpHub.Modules.Notifications.Web.ViewModels;
using CpHub.SharedKernel;

namespace CpHub.Modules.Notifications.Web;

/// <summary>
/// The public door between the controller and the internal handlers (same pattern as the Judge module:
/// MVC needs a public controller, the spec keeps handlers internal). Speaks only in ViewModels.
/// </summary>
public interface INotificationPages
{
    Task<NotificationsPageVm> InboxAsync(int userId, CancellationToken ct = default);
    Task<int> UnreadCountAsync(int userId, CancellationToken ct = default);
    Task<Result> MarkReadAsync(int userId, string? notificationId, CancellationToken ct = default);
    Task<NotificationSettingsVm> SettingsAsync(int userId, CancellationToken ct = default);
    Task SaveSettingsAsync(int userId, IReadOnlyCollection<string> inApp, IReadOnlyCollection<string> email, CancellationToken ct = default);
}

internal sealed class NotificationPages(
    NotificationHandlers handlers) : INotificationPages
{
    public Task<NotificationsPageVm> InboxAsync(int userId, CancellationToken ct = default) => handlers.Inbox.HandleAsync(new(userId), ct);
    public Task<int> UnreadCountAsync(int userId, CancellationToken ct = default) => handlers.Store.UnreadCountAsync(userId, ct);
    public Task<Result> MarkReadAsync(int userId, string? notificationId, CancellationToken ct = default) => handlers.MarkRead.HandleAsync(new(userId, notificationId), ct);
    public Task<NotificationSettingsVm> SettingsAsync(int userId, CancellationToken ct = default) => handlers.GetSettings.HandleAsync(new(userId), ct);
    public Task SaveSettingsAsync(int userId, IReadOnlyCollection<string> inApp, IReadOnlyCollection<string> email, CancellationToken ct = default)
        => handlers.SaveSettings.HandleAsync(new(userId, inApp, email), ct);
}

/// <summary>Bundles the handlers so the facade constructor stays short.</summary>
internal sealed record NotificationHandlers(
    Application.GetInboxHandler Inbox,
    Application.MarkReadHandler MarkRead,
    Application.GetSettingsHandler GetSettings,
    Application.SaveSettingsHandler SaveSettings,
    Application.INotificationStore Store);

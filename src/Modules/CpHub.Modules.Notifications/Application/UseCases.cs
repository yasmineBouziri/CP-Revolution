using CpHub.Modules.Notifications.Domain;
using CpHub.Modules.Notifications.Web.ViewModels;
using CpHub.SharedKernel;
using Microsoft.Extensions.Options;

namespace CpHub.Modules.Notifications.Application;

// CQRS-lite (spec 3.7): one query or command record, one handler with one HandleAsync.

internal sealed record GetInboxQuery(int UserId);

internal sealed class GetInboxHandler(INotificationStore store, IClock clock, IOptions<NotificationsOptions> options)
{
    public async Task<NotificationsPageVm> HandleAsync(GetInboxQuery query, CancellationToken ct = default)
    {
        var items = await store.ListAsync(query.UserId, options.Value.InboxSize, ct);
        var unread = await store.UnreadCountAsync(query.UserId, ct);
        var now = clock.UtcNow;
        return new NotificationsPageVm(
            unread,
            items.Select(n => new NotificationItemVm(n.Id, n.Type, n.Title, n.Body, n.Link, n.IsRead, RelativeAge.Format(n.CreatedAtUtc, now))).ToList());
    }
}

internal sealed record MarkReadCommand(int UserId, string? NotificationId); // null id = all

internal sealed class MarkReadHandler(INotificationStore store)
{
    public async Task<Result> HandleAsync(MarkReadCommand command, CancellationToken ct = default)
    {
        if (command.NotificationId is null)
        {
            await store.MarkAllReadAsync(command.UserId, ct);
            return Result.Success();
        }
        return await store.MarkReadAsync(command.UserId, command.NotificationId, ct)
            ? Result.Success()
            : Result.Failure(new Error("Notifications.NotFound", "Notification not found"));
    }
}

internal sealed record GetSettingsQuery(int UserId);

internal sealed class GetSettingsHandler(INotificationSettingsStore store)
{
    public async Task<NotificationSettingsVm> HandleAsync(GetSettingsQuery query, CancellationToken ct = default)
    {
        var settings = await store.GetAsync(query.UserId, ct);
        return new NotificationSettingsVm(NotificationTypes.Catalog
            .Select(c =>
            {
                var pref = settings.For(c.Type);
                return new NotificationTypeSettingVm(c.Type, c.Label, pref.InApp, pref.Email);
            })
            .ToList());
    }
}

internal sealed record SaveSettingsCommand(int UserId, IReadOnlyCollection<string> InApp, IReadOnlyCollection<string> Email);

internal sealed class SaveSettingsHandler(INotificationSettingsStore store)
{
    public async Task HandleAsync(SaveSettingsCommand command, CancellationToken ct = default)
    {
        var inApp = new HashSet<string>(command.InApp, StringComparer.OrdinalIgnoreCase);
        var email = new HashSet<string>(command.Email, StringComparer.OrdinalIgnoreCase);
        var settings = new NotificationSettings { UserId = command.UserId };
        foreach (var (type, _, _) in NotificationTypes.Catalog) // unknown types posted by a client are ignored
            settings.ByType[type] = new ChannelPreference(inApp.Contains(type), email.Contains(type));
        await store.SaveAsync(settings, ct);
    }
}

internal static class RelativeAge
{
    public static string Format(DateTime thenUtc, DateTime nowUtc)
    {
        var d = nowUtc - thenUtc;
        if (d < TimeSpan.FromMinutes(1)) return "just now";
        if (d < TimeSpan.FromHours(1)) return $"{(int)d.TotalMinutes} min ago";
        if (d < TimeSpan.FromDays(1)) return $"{(int)d.TotalHours} h ago";
        if (d < TimeSpan.FromDays(7)) return $"{(int)d.TotalDays} d ago";
        return thenUtc.ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
    }
}

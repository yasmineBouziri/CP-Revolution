namespace CpHub.Modules.Notifications.Web.ViewModels;

/// <summary>Screen contract of /notifications.</summary>
public sealed record NotificationsPageVm(int UnreadCount, IReadOnlyList<NotificationItemVm> Items);

public sealed record NotificationItemVm(string Id, string Type, string Title, string Body, string? Link, bool IsRead, string Age);

/// <summary>Screen contract of /settings/notifications.</summary>
public sealed record NotificationSettingsVm(IReadOnlyList<NotificationTypeSettingVm> Types);

public sealed record NotificationTypeSettingVm(string Type, string Label, bool InApp, bool Email);

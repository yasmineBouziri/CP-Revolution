namespace CpHub.Modules.Notifications.Domain;

/// <summary>One message in a user's bell. Stored as a document (MongoDB "notifications", TTL 90 days).</summary>
internal sealed class Notification
{
    public required string Id { get; init; }
    public required int UserId { get; init; }
    public required string Type { get; init; }
    public required string Title { get; init; }
    public required string Body { get; init; }
    public string? Link { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public bool IsRead { get; private set; }

    public void MarkRead() => IsRead = true;
}

/// <summary>The notification types the platform sends. A type decides the default channels.</summary>
internal static class NotificationTypes
{
    public const string Welcome = "welcome";
    public const string AnswerPosted = "answer-posted";
    public const string AnswerAccepted = "answer-accepted";
    public const string ResourceReviewed = "resource-reviewed";
    public const string Reminder = "reminder";
    public const string QuestCompleted = "quest-completed";
    public const string Badge = "badge";
    public const string Parent = "parent";
    public const string General = "general";

    /// <summary>Types shown on the settings page, with a label and the e-mail default.</summary>
    public static readonly IReadOnlyList<(string Type, string Label, bool EmailByDefault)> Catalog =
    [
        (Reminder, "Event reminders", true),
        (AnswerPosted, "New answers to my posts", false),
        (AnswerAccepted, "My answer was accepted", true),
        (ResourceReviewed, "My resource was reviewed", true),
        (Badge, "Badges and streaks", false),
        (Welcome, "Welcome and account", true),
        (General, "Other announcements", false)
    ];

    public static bool EmailByDefault(string type)
        => Catalog.Any(c => c.Type == type && c.EmailByDefault);
}

/// <summary>A user's choice for one type: in the bell, by e-mail, or both.</summary>
internal sealed record ChannelPreference(bool InApp, bool Email);

/// <summary>Per-user, per-type channel settings. Missing types fall back to the defaults of <see cref="NotificationTypes"/>.</summary>
internal sealed class NotificationSettings
{
    public required int UserId { get; init; }
    public Dictionary<string, ChannelPreference> ByType { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    public ChannelPreference For(string type)
        => type == NotificationTypes.Parent
            ? new ChannelPreference(InApp: true, Email: true) // parent consent mail cannot be switched off
            : ByType.TryGetValue(type, out var pref) ? pref : new ChannelPreference(InApp: true, Email: NotificationTypes.EmailByDefault(type));
}

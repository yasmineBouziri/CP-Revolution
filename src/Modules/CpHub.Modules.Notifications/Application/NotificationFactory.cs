using CpHub.Contracts;
using CpHub.Modules.Notifications.Domain;

namespace CpHub.Modules.Notifications.Application;

/// <summary>
/// Factory (spec 3.9): turns a platform event into the notifications it should produce. One method per event,
/// so the wording of every message lives in one place.
/// </summary>
internal static class NotificationFactory
{
    public static IEnumerable<NotificationRequest> From(UserRegistered e)
    {
        yield return e.IsKid
            ? new NotificationRequest(e.UserId, NotificationTypes.Welcome, "Welcome to CP Hub Kids!", "Bug is waiting for you on the adventure map.", "/kids")
            : new NotificationRequest(e.UserId, NotificationTypes.Welcome, "Welcome to CP Hub", "Take the placement test to get your personal notebook.", "/placement");
    }

    public static IEnumerable<NotificationRequest> From(AnswerPosted e)
    {
        if (e.PostAuthorId == e.AnswerAuthorId)
            yield break; // nobody needs to hear about their own answer
        yield return new NotificationRequest(e.PostAuthorId, NotificationTypes.AnswerPosted,
            "New answer to your post", "Someone answered your post in the community.", $"/community/post/{e.PostId}");
    }

    public static IEnumerable<NotificationRequest> From(AnswerAccepted e)
    {
        yield return new NotificationRequest(e.AnswerAuthorId, NotificationTypes.AnswerAccepted,
            "Your answer was accepted", "Your answer is now pinned under the post. Thank you for helping!", $"/community/post/{e.PostId}");
    }

    public static IEnumerable<NotificationRequest> From(ResourceApproved e)
    {
        yield return new NotificationRequest(e.UploaderId, NotificationTypes.ResourceReviewed,
            "Your resource was approved", "It is now visible to everyone.", "/resources");
    }

    public static IEnumerable<NotificationRequest> From(ResourceRejected e)
    {
        var body = string.IsNullOrWhiteSpace(e.Note) ? "A mentor reviewed it and did not approve it." : $"Mentor note: {e.Note}";
        yield return new NotificationRequest(e.UploaderId, NotificationTypes.ResourceReviewed, "Your resource was not approved", body, "/resources");
    }

    public static IEnumerable<NotificationRequest> From(QuestCompleted e)
    {
        var stars = Math.Clamp(e.Stars, 0, 3);
        yield return new NotificationRequest(e.UserId, NotificationTypes.QuestCompleted,
            "Quest complete!", $"You earned {stars} star{(stars == 1 ? "" : "s")}. A new scroll is in your backpack.", "/kids");
    }
}

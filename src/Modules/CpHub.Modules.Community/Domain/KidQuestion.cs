namespace CpHub.Modules.Community.Domain;

internal sealed record MentorReply(int MentorId, string Text, DateTime At);

/// <summary>
/// A kid's question (community_kid_questions): reaches mentors only, and mentor replies are the only
/// user content a kid sees (spec 3.10, 8.6). No comments, no private messages.
/// </summary>
internal sealed class KidQuestion
{
    public required string Id { get; init; }
    public required int KidId { get; init; }
    public required string Text { get; init; }
    public string? Context { get; init; }
    public DateTime CreatedAt { get; init; }
    public List<MentorReply> Replies { get; init; } = [];

    public bool IsAnswered => Replies.Count > 0;
}

using CpHub.Contracts;
using CpHub.SharedKernel;

namespace CpHub.Modules.Community.Domain;

internal sealed record CodeSnippet(string Language, string Text);
internal sealed record ProblemRef(string Url, string UrlKey, string Platform);

internal sealed class Comment
{
    public required string Id { get; init; }
    public required int AuthorId { get; init; }
    public required string Text { get; init; }
    public bool IsMentor { get; init; }
    public DateTime CreatedAt { get; init; }
}

internal sealed class Answer
{
    public required string Id { get; init; }
    public required int AuthorId { get; init; }
    public bool IsMentor { get; init; }
    public required string BodyMd { get; init; }
    public CodeSnippet? Code { get; init; }
    public bool Accepted { get; internal set; }
    public bool IsDeleted { get; internal set; }
    public HashSet<int> HelpfulVoters { get; init; } = [];
    public List<Comment> Comments { get; init; } = [];
    public DateTime CreatedAt { get; init; }
}

/// <summary>
/// One feed post with its answers and comments nested: one MongoDB document in "community_posts" (spec 7.8).
/// Every rule that changes a post lives here, so controllers and handlers cannot bypass it.
/// </summary>
internal sealed class Post
{
    public required string Id { get; init; }
    public required PostKind Kind { get; init; }
    public required int AuthorId { get; init; }
    public required string Category { get; set; }
    public List<string> Tags { get; init; } = [];
    public bool KidsVisible { get; private set; }
    public required string Title { get; set; }
    public required string BodyMd { get; set; }
    public CodeSnippet? Code { get; set; }
    public int? LessonId { get; init; }
    public ProblemRef? Problem { get; init; }
    public string? PinnedAnswerId { get; private set; }
    public HashSet<int> HelpfulVoters { get; init; } = [];
    public HashSet<int> SavedBy { get; init; } = [];
    public List<Answer> Answers { get; init; } = [];
    public List<Comment> Comments { get; init; } = [];
    public DateTime CreatedAt { get; init; }
    public DateTime? EditedAt { get; set; }
    public bool IsDeleted { get; private set; }

    public IEnumerable<Answer> VisibleAnswers => Answers.Where(a => !a.IsDeleted);

    public static Post Create(string id, PostKind kind, int authorId, string category, IEnumerable<string> tags, string title, string bodyMd,
        CodeSnippet? code, int? lessonId, ProblemRef? problem, bool kidsVisible, DateTime now)
    {
        var post = new Post
        {
            Id = id, Kind = kind, AuthorId = authorId, Category = category, Tags = tags.ToList(), Title = title, BodyMd = bodyMd,
            Code = code, LessonId = lessonId, Problem = problem, CreatedAt = now
        };
        post.KidsVisible = kidsVisible;
        return post;
    }

    /// <summary>Helpful vote toggle. No voting on your own post (spec 6.3). Returns true when the vote is now on.</summary>
    public Result<bool> ToggleHelpful(int userId) => Toggle(HelpfulVoters, userId, AuthorId);

    public Result<bool> ToggleAnswerHelpful(string answerId, int userId)
        => FindAnswer(answerId) is { } a ? Toggle(a.HelpfulVoters, userId, a.AuthorId) : Result.Failure<bool>(CommunityErrors.AnswerNotFound);

    private static Result<bool> Toggle(HashSet<int> voters, int userId, int authorId)
    {
        if (userId == authorId)
            return Result.Failure<bool>(CommunityErrors.OwnContent);
        if (voters.Remove(userId))
            return Result.Success(false);
        voters.Add(userId);
        return Result.Success(true);
    }

    public Answer AddAnswer(string id, int authorId, bool isMentor, string bodyMd, CodeSnippet? code, DateTime now)
    {
        var answer = new Answer { Id = id, AuthorId = authorId, IsMentor = isMentor, BodyMd = bodyMd, Code = code, CreatedAt = now };
        Answers.Add(answer);
        return answer;
    }

    public void AddComment(Comment comment, string? answerId = null)
    {
        if (answerId is null)
            Comments.Add(comment);
        else
            FindAnswer(answerId)?.Comments.Add(comment);
    }

    /// <summary>Only the asker or a mentor accepts an answer; it is pinned under the post (one at a time).</summary>
    public Result<Answer> Accept(string answerId, int actorId, bool actorIsMentor)
    {
        if (actorId != AuthorId && !actorIsMentor)
            return Result.Failure<Answer>(CommunityErrors.NotAllowed);
        var answer = FindAnswer(answerId);
        if (answer is null)
            return Result.Failure<Answer>(CommunityErrors.AnswerNotFound);
        foreach (var a in Answers)
            a.Accepted = false;
        answer.Accepted = true;
        PinnedAnswerId = answer.Id;
        return Result.Success(answer);
    }

    /// <summary>The author sets "visible to kids"; a mentor may override either way (spec 8.6).</summary>
    public Result SetKidsVisible(bool value, int actorId, bool actorIsMentor)
    {
        if (actorId != AuthorId && !actorIsMentor)
            return Result.Failure(CommunityErrors.NotAllowed);
        KidsVisible = value;
        return Result.Success();
    }

    public void Remove() => IsDeleted = true; // soft delete

    public void RemoveAnswer(string answerId)
    {
        if (FindAnswer(answerId) is not { } a)
            return;
        a.IsDeleted = true;
        if (PinnedAnswerId == a.Id)
        {
            a.Accepted = false;
            PinnedAnswerId = null;
        }
    }

    public Answer? FindAnswer(string id) => Answers.FirstOrDefault(a => a.Id == id && !a.IsDeleted);
    public Answer? Pinned => PinnedAnswerId is null ? null : FindAnswer(PinnedAnswerId);
}

internal static class CommunityErrors
{
    public static readonly Error PostNotFound = new("Community.PostNotFound", "This post does not exist.");
    public static readonly Error AnswerNotFound = new("Community.AnswerNotFound", "This answer does not exist.");
    public static readonly Error OwnContent = new("Community.OwnContent", "You cannot vote on your own post.");
    public static readonly Error NotAllowed = new("Community.NotAllowed", "You are not allowed to do that.");
    public static readonly Error KidsNotAllowed = new("Community.Kids", "Kids use the mentor corner instead.");
    public static readonly Error Invalid = new("Community.Invalid", "Please check the form.");
}

/// <summary>Feed categories (the feed menu of board 6).</summary>
internal static class Categories
{
    public const string HelpWithProblem = "Help with a problem";
    public const string LearningPath = "Learning path";
    public const string ContestsAndEvents = "Contests and events";
    public const string UniversityClubs = "University clubs";

    public static readonly IReadOnlyList<(string Key, string Label)> All =
    [
        ("help", HelpWithProblem), ("learning", LearningPath), ("contests", ContestsAndEvents), ("clubs", UniversityClubs)
    ];

    public static string? LabelFor(string? key) => All.FirstOrDefault(c => c.Key == key).Label;
    public static bool IsValid(string? label) => All.Any(c => c.Label == label);
}

/// <summary>A report sent to the moderation queue (community_reports).</summary>
internal sealed class Report
{
    public required string Id { get; init; }
    public required int ReporterId { get; init; }
    public required string PostId { get; init; }
    public string? AnswerId { get; init; }
    public required string Reason { get; init; }
    public DateTime CreatedAt { get; init; }
    public bool Resolved { get; set; }
}

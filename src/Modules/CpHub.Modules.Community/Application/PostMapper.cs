using CpHub.Contracts;
using CpHub.Modules.Community.Domain;
using CpHub.Modules.Community.Web.ViewModels;

namespace CpHub.Modules.Community.Application;

/// <summary>Domain post -> screen contracts. The viewer decides which buttons are allowed.</summary>
internal sealed record Viewer(int? UserId, bool IsMentor, bool IsKid)
{
    public bool IsMember => UserId is not null && !IsKid;
}

internal static class PostMapper
{
    public static PostCardVm Card(Post p, IReadOnlyDictionary<int, UserSummary> users, Viewer viewer, DateTime now)
    {
        var pinned = p.Pinned is { } a ? Answer(p, a, users, viewer, now) : null;
        return new PostCardVm(
            p.Id, $"/community/post/{p.Id}", Author(users, p.AuthorId, false), p.Kind, p.Category, SafeText.RelativeAge(p.CreatedAt, now),
            p.Title, SafeText.ToHtml(p.BodyMd), p.Code is null ? null : new CodeVm(p.Code.Language, p.Code.Text), pinned,
            p.HelpfulVoters.Count, p.VisibleAnswers.Count(),
            p.LessonId is int lid ? new LessonLinkVm(lid, $"/learn/lesson/{lid}", $"Lesson {lid}") : null,
            p.KidsVisible, p.Tags, p.Problem is null ? null : new ProblemLinkVm(p.Problem.Url, p.Problem.Platform),
            viewer.UserId is int u1 && p.HelpfulVoters.Contains(u1),
            viewer.UserId is int u2 && p.SavedBy.Contains(u2),
            viewer.IsMember && viewer.UserId != p.AuthorId);
    }

    public static AnswerVm Answer(Post p, Answer a, IReadOnlyDictionary<int, UserSummary> users, Viewer viewer, DateTime now)
        => new(a.Id, Author(users, a.AuthorId, a.IsMentor), SafeText.ToHtml(a.BodyMd), a.Code is null ? null : new CodeVm(a.Code.Language, a.Code.Text),
            a.HelpfulVoters.Count, a.Accepted, SafeText.RelativeAge(a.CreatedAt, now),
            viewer.UserId is int u && a.HelpfulVoters.Contains(u),
            viewer.IsMember && viewer.UserId != a.AuthorId,
            viewer.IsMember && !a.Accepted && (viewer.UserId == p.AuthorId || viewer.IsMentor),
            a.Comments.Select(c => Comment(c, users, now)).ToList());

    public static CommentVm Comment(Comment c, IReadOnlyDictionary<int, UserSummary> users, DateTime now)
        => new(Author(users, c.AuthorId, c.IsMentor), c.Text, SafeText.RelativeAge(c.CreatedAt, now));

    public static IEnumerable<int> PeopleIn(Post p)
        => new[] { p.AuthorId }
            .Concat(p.Answers.Select(a => a.AuthorId))
            .Concat(p.Answers.SelectMany(a => a.Comments).Select(c => c.AuthorId))
            .Concat(p.Comments.Select(c => c.AuthorId));

    private static AuthorVm Author(IReadOnlyDictionary<int, UserSummary> users, int id, bool isMentor)
        => AuthorLookup.ToVm(users[id], isMentor);
}

using CpHub.Contracts;
using CpHub.Modules.Community.Application;
using CpHub.Modules.Community.Domain;
using CpHub.Modules.Community.Web.ViewModels;
using CpHub.SharedKernel;

namespace CpHub.Modules.Community.Web;

/// <summary>Public door from controllers and ViewComponents to the internal use cases, for the current user.</summary>
public interface ICommunityPages
{
    bool IsKid { get; }
    bool IsMentor { get; }
    bool CanModerate { get; }

    Task<FeedPageVm> FeedAsync(string? category, bool savedOnly, string? text, string? tag, int page, string? message, CancellationToken ct = default);
    Task<PostPageVm?> PostAsync(string id, string? message, bool isError, CancellationToken ct = default);
    ComposeVm NewCompose(PostKind kind, int? lessonId, string? category);
    Task<(string? PostId, ComposeVm? Form)> ComposeAsync(ComposeInput input, CancellationToken ct = default);

    Task<Result> AnswerAsync(string postId, string? body, string? code, string? language, CancellationToken ct = default);
    Task<Result> CommentAsync(string postId, string? answerId, string? text, CancellationToken ct = default);
    Task<Result<bool>> ToggleHelpfulAsync(string postId, string? answerId, CancellationToken ct = default);
    Task<Result> AcceptAsync(string postId, string answerId, CancellationToken ct = default);
    Task<Result<bool>> ToggleSaveAsync(string postId, CancellationToken ct = default);
    Task<Result> SetKidsVisibleAsync(string postId, bool value, CancellationToken ct = default);
    Task<Result> ReportAsync(string postId, string? answerId, string? reason, CancellationToken ct = default);
    Task<Result> DeleteAsync(string postId, CancellationToken ct = default);

    Task<KidsCornerVm> KidsCornerAsync(bool justAsked, CancellationToken ct = default);
    Task<Result> AskMentorAsync(string? text, string? context, CancellationToken ct = default);
    Task<MentorQueueVm> MentorQueueAsync(bool showAnswered, CancellationToken ct = default);
    Task<Result> ReplyToKidAsync(string questionId, string? text, CancellationToken ct = default);

    Task<TrendingVm> TrendingAsync(CancellationToken ct = default);
}

/// <summary>Posted fields of /community/compose.</summary>
public sealed record ComposeInput(PostKind Kind, string? Title, string? Body, string? Code, string? CodeLanguage, string? Category,
    string? Tags, string? ProblemUrl, int? LessonId, bool KidsVisible);

internal sealed class CommunityPages(
    ICurrentUser currentUser,
    FeedHandler feed,
    PostPageHandler postPage,
    CreatePostHandler create,
    PostActions actions,
    KidsCornerHandler kidsCorner,
    KidQuestionActions kidQuestions,
    MentorQueueHandler mentorQueue,
    TrendingHandler trending) : ICommunityPages
{
    public bool IsKid => currentUser.IsKid;
    public bool IsMentor => !IsKid && (currentUser.IsInRole(Roles.Mentor) || currentUser.IsInRole(Roles.Admin));
    public bool CanModerate => IsMentor;

    private Viewer Me => new(currentUser.UserId, IsMentor, IsKid);

    public Task<FeedPageVm> FeedAsync(string? category, bool savedOnly, string? text, string? tag, int page, string? message, CancellationToken ct = default)
        => feed.HandleAsync(new FeedQuery(Me, category, savedOnly, text, tag, page, message), ct);

    public async Task<PostPageVm?> PostAsync(string id, string? message, bool isError, CancellationToken ct = default)
    {
        var r = await postPage.HandleAsync(new PostPageQuery(Me, id, CanModerate, message, isError), ct);
        return r.IsSuccess ? r.Value : null;
    }

    public ComposeVm NewCompose(PostKind kind, int? lessonId, string? category)
        => new(kind is PostKind.Resource ? PostKind.Question : kind, "", "", null,
            Categories.LabelFor(category) ?? (kind == PostKind.Tip ? Categories.LearningPath : Categories.HelpWithProblem),
            "", null, lessonId, false, Categories.All.Select(c => c.Label).ToList(), [], null);

    public async Task<(string? PostId, ComposeVm? Form)> ComposeAsync(ComposeInput i, CancellationToken ct = default)
    {
        var outcome = await create.HandleAsync(new CreatePostCommand(Me, i.Kind, i.Title, i.Body, i.Code, i.CodeLanguage, i.Category, i.Tags,
            i.ProblemUrl, i.LessonId, i.KidsVisible), ct);
        if (outcome.Succeeded)
            return (outcome.PostId, null);
        return (null, new ComposeVm(i.Kind, i.Title ?? "", i.Body ?? "", i.Code, i.Category ?? "", i.Tags ?? "", i.ProblemUrl, i.LessonId, i.KidsVisible,
            Categories.All.Select(c => c.Label).ToList(), outcome.Errors,
            outcome.DuplicateOf is null ? null : $"/community/post/{outcome.DuplicateOf}"));
    }

    public Task<Result> AnswerAsync(string postId, string? body, string? code, string? language, CancellationToken ct = default) => actions.AnswerAsync(Me, postId, body, code, language, ct);
    public Task<Result> CommentAsync(string postId, string? answerId, string? text, CancellationToken ct = default) => actions.CommentAsync(Me, postId, answerId, text, ct);
    public Task<Result<bool>> ToggleHelpfulAsync(string postId, string? answerId, CancellationToken ct = default) => actions.ToggleHelpfulAsync(Me, postId, answerId, ct);
    public Task<Result> AcceptAsync(string postId, string answerId, CancellationToken ct = default) => actions.AcceptAsync(Me, postId, answerId, ct);
    public Task<Result<bool>> ToggleSaveAsync(string postId, CancellationToken ct = default) => actions.ToggleSaveAsync(Me, postId, ct);
    public Task<Result> SetKidsVisibleAsync(string postId, bool value, CancellationToken ct = default) => actions.SetKidsVisibleAsync(Me, postId, value, ct);
    public Task<Result> ReportAsync(string postId, string? answerId, string? reason, CancellationToken ct = default) => actions.ReportAsync(Me, postId, answerId, reason, ct);
    public Task<Result> DeleteAsync(string postId, CancellationToken ct = default) => actions.DeleteAsync(Me, postId, CanModerate, ct);

    public Task<KidsCornerVm> KidsCornerAsync(bool justAsked, CancellationToken ct = default) => kidsCorner.HandleAsync(currentUser.UserId ?? 0, justAsked, ct);

    public Task<Result> AskMentorAsync(string? text, string? context, CancellationToken ct = default)
        => IsKid && currentUser.UserId is int kid ? kidQuestions.AskAsync(kid, text, context, ct) : Task.FromResult(Result.Failure(CommunityErrors.NotAllowed));

    public Task<MentorQueueVm> MentorQueueAsync(bool showAnswered, CancellationToken ct = default) => mentorQueue.HandleAsync(showAnswered, ct);

    public Task<Result> ReplyToKidAsync(string questionId, string? text, CancellationToken ct = default)
        => IsMentor && currentUser.UserId is int mentor ? kidQuestions.ReplyAsync(mentor, questionId, text, ct) : Task.FromResult(Result.Failure(CommunityErrors.NotAllowed));

    public Task<TrendingVm> TrendingAsync(CancellationToken ct = default) => trending.HandleAsync(ct: ct);
}

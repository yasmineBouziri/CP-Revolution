using CpHub.Contracts;
using CpHub.Modules.Community.Domain;
using CpHub.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CpHub.Modules.Community.Application;

internal static class Ids
{
    public static string New() => Guid.NewGuid().ToString("N")[..16];
}

internal sealed record CreatePostCommand(Viewer Viewer, PostKind Kind, string? Title, string? Body, string? Code, string? CodeLanguage,
    string? Category, string? Tags, string? ProblemUrl, int? LessonId, bool KidsVisible);

/// <summary>Either the new post id, or the reasons it was refused. DuplicateOf is set when the problem was already shared.</summary>
internal sealed record CreatePostOutcome(string? PostId, IReadOnlyList<string> Errors, string? DuplicateOf = null)
{
    public bool Succeeded => PostId is not null;
}

internal sealed class CreatePostHandler(ICommunityStore store, IClock clock, IOptions<CommunityOptions> options, IServiceProvider services)
{
    public async Task<CreatePostOutcome> HandleAsync(CreatePostCommand c, CancellationToken ct = default)
    {
        if (!c.Viewer.IsMember || c.Viewer.UserId is not int userId)
            return new(null, [CommunityErrors.KidsNotAllowed.Message]);

        var o = options.Value;
        var errors = new List<string>();
        var title = (c.Title ?? string.Empty).Trim();
        var body = (c.Body ?? string.Empty).Trim();
        var code = string.IsNullOrWhiteSpace(c.Code) ? null : c.Code.TrimEnd();

        if (c.Kind == PostKind.Resource)
            errors.Add("Resources are shared from the Resources page.");
        if (title.Length is < 5)
            errors.Add("Give a title of at least 5 characters.");
        if (title.Length > o.MaxTitle)
            errors.Add($"The title is limited to {o.MaxTitle} characters.");
        if (body.Length == 0 && c.Kind != PostKind.Problem)
            errors.Add("Write a few words in the body.");
        if (body.Length > o.MaxBody)
            errors.Add($"The body is limited to {o.MaxBody} characters.");
        if (code?.Length > o.MaxCode)
            errors.Add($"Code is limited to {o.MaxCode} characters.");
        if (!Categories.IsValid(c.Category))
            errors.Add("Choose a category.");

        ProblemRef? problem = null;
        if (c.Kind == PostKind.Problem)
        {
            problem = ProblemUrl.Parse(c.ProblemUrl);
            if (problem is null)
                errors.Add("Paste the link of the problem (https://...).");
            else if (await store.FindByProblemKeyAsync(problem.UrlKey, ct) is { } existing)
                return new(null, ["This problem was already shared. Join the discussion instead."], existing.Id);
        }

        if (errors.Count > 0)
            return new(null, errors);

        var post = Post.Create(Ids.New(), c.Kind, userId, c.Category!, SafeText.Tags(c.Tags), title, body,
            code is null ? null : new CodeSnippet(string.IsNullOrWhiteSpace(c.CodeLanguage) ? "cpp" : c.CodeLanguage.Trim().ToLowerInvariant(), code),
            c.LessonId, problem, c.KidsVisible, clock.UtcNow);
        await store.AddPostAsync(post, ct);

        if (services.GetService<IActivityRecorder>() is { } activity)
            await activity.RecordAsync(userId, "post", post.Id, 0, ct);

        return new(post.Id, []);
    }
}

/// <summary>Answers, comments, votes, accept, save, kids flag, delete: the small actions on a post.</summary>
internal sealed class PostActions(ICommunityStore store, IClock clock, IEventBus bus, IServiceProvider services)
{
    public async Task<Result> AnswerAsync(Viewer v, string postId, string? body, string? code, string? language, CancellationToken ct = default)
    {
        if (!v.IsMember || v.UserId is not int userId)
            return Result.Failure(CommunityErrors.NotAllowed);
        var text = (body ?? string.Empty).Trim();
        if (text.Length < 2 || text.Length > 8000)
            return Result.Failure(new Error(CommunityErrors.Invalid.Code, "Write an answer between 2 and 8000 characters."));
        var post = await LivePostAsync(postId, ct);
        if (post is null)
            return Result.Failure(CommunityErrors.PostNotFound);

        post.AddAnswer(Ids.New(), userId, v.IsMentor, text,
            string.IsNullOrWhiteSpace(code) ? null : new CodeSnippet(string.IsNullOrWhiteSpace(language) ? "cpp" : language.Trim().ToLowerInvariant(), code.TrimEnd()),
            clock.UtcNow);
        await store.SavePostAsync(post, ct);

        if (post.AuthorId != userId)
            await bus.PublishAsync(new AnswerPosted(post.AuthorId, userId, post.Id), ct);
        return Result.Success();
    }

    public async Task<Result> CommentAsync(Viewer v, string postId, string? answerId, string? text, CancellationToken ct = default)
    {
        if (!v.IsMember || v.UserId is not int userId)
            return Result.Failure(CommunityErrors.NotAllowed);
        var clean = (text ?? string.Empty).Trim();
        if (clean.Length is < 1 or > 600)
            return Result.Failure(new Error(CommunityErrors.Invalid.Code, "Comments are 1 to 600 characters."));
        var post = await LivePostAsync(postId, ct);
        if (post is null || (answerId is not null && post.FindAnswer(answerId) is null))
            return Result.Failure(CommunityErrors.PostNotFound);

        post.AddComment(new Comment { Id = Ids.New(), AuthorId = userId, Text = clean, IsMentor = v.IsMentor, CreatedAt = clock.UtcNow }, answerId);
        await store.SavePostAsync(post, ct);
        return Result.Success();
    }

    public async Task<Result<bool>> ToggleHelpfulAsync(Viewer v, string postId, string? answerId, CancellationToken ct = default)
    {
        if (!v.IsMember || v.UserId is not int userId)
            return Result.Failure<bool>(CommunityErrors.NotAllowed);
        var post = await LivePostAsync(postId, ct);
        if (post is null)
            return Result.Failure<bool>(CommunityErrors.PostNotFound);

        var result = answerId is null ? post.ToggleHelpful(userId) : post.ToggleAnswerHelpful(answerId, userId);
        if (result.IsSuccess)
            await store.SavePostAsync(post, ct);
        return result;
    }

    public async Task<Result> AcceptAsync(Viewer v, string postId, string answerId, CancellationToken ct = default)
    {
        if (!v.IsMember || v.UserId is not int userId)
            return Result.Failure(CommunityErrors.NotAllowed);
        var post = await LivePostAsync(postId, ct);
        if (post is null)
            return Result.Failure(CommunityErrors.PostNotFound);

        var wasPinned = post.PinnedAnswerId;
        var accepted = post.Accept(answerId, userId, v.IsMentor);
        if (accepted.IsFailure)
            return Result.Failure(accepted.Error);
        await store.SavePostAsync(post, ct);

        if (wasPinned != answerId)
            await bus.PublishAsync(new AnswerAccepted(accepted.Value!.AuthorId, post.Id), ct);
        return Result.Success();
    }

    /// <summary>Save toggle. Saving also copies the post to the notebook when the Notebook module is loaded.</summary>
    public async Task<Result<bool>> ToggleSaveAsync(Viewer v, string postId, CancellationToken ct = default)
    {
        if (!v.IsMember || v.UserId is not int userId)
            return Result.Failure<bool>(CommunityErrors.NotAllowed);
        var post = await LivePostAsync(postId, ct);
        if (post is null)
            return Result.Failure<bool>(CommunityErrors.PostNotFound);

        var saved = post.SavedBy.Add(userId);
        if (!saved)
            post.SavedBy.Remove(userId);
        await store.SavePostAsync(post, ct);

        if (saved && services.GetService<INotebookService>() is { } notebook)
            await notebook.SaveAsync(userId, new SavedItem(SavedItemKind.Post, post.Id, post.Title, $"/community/post/{post.Id}"), ct);
        return Result.Success(saved);
    }

    public async Task<Result> SetKidsVisibleAsync(Viewer v, string postId, bool value, CancellationToken ct = default)
    {
        if (!v.IsMember || v.UserId is not int userId)
            return Result.Failure(CommunityErrors.NotAllowed);
        var post = await LivePostAsync(postId, ct);
        if (post is null)
            return Result.Failure(CommunityErrors.PostNotFound);
        var r = post.SetKidsVisible(value, userId, v.IsMentor);
        if (r.IsSuccess)
            await store.SavePostAsync(post, ct);
        return r;
    }

    public async Task<Result> DeleteAsync(Viewer v, string postId, bool canModerate, CancellationToken ct = default)
    {
        var post = await LivePostAsync(postId, ct);
        if (post is null)
            return Result.Failure(CommunityErrors.PostNotFound);
        if (v.UserId != post.AuthorId && !canModerate)
            return Result.Failure(CommunityErrors.NotAllowed);
        post.Remove();
        await store.SavePostAsync(post, ct);
        return Result.Success();
    }

    public async Task<Result> ReportAsync(Viewer v, string postId, string? answerId, string? reason, CancellationToken ct = default)
    {
        if (!v.IsMember || v.UserId is not int userId)
            return Result.Failure(CommunityErrors.NotAllowed);
        var clean = (reason ?? string.Empty).Trim();
        if (clean.Length is < 3 or > 300)
            return Result.Failure(new Error(CommunityErrors.Invalid.Code, "Tell the moderators why (3 to 300 characters)."));
        var post = await LivePostAsync(postId, ct);
        if (post is null || (answerId is not null && post.FindAnswer(answerId) is null))
            return Result.Failure(CommunityErrors.PostNotFound);

        await store.AddReportAsync(new Report { Id = Ids.New(), ReporterId = userId, PostId = postId, AnswerId = answerId, Reason = clean, CreatedAt = clock.UtcNow }, ct);
        return Result.Success();
    }

    private async Task<Post?> LivePostAsync(string id, CancellationToken ct)
        => await store.GetPostAsync(id, ct) is { IsDeleted: false } p ? p : null;
}

/// <summary>Kid questions: kids ask, mentors reply (spec 3.10). The kid is told in-app, never by e-mail.</summary>
internal sealed class KidQuestionActions(ICommunityStore store, IClock clock, IServiceProvider services)
{
    public async Task<Result> AskAsync(int kidId, string? text, string? context, CancellationToken ct = default)
    {
        var clean = (text ?? string.Empty).Trim();
        if (clean.Length is < 3 or > 1000)
            return Result.Failure(new Error(CommunityErrors.Invalid.Code, "Write your question in 3 to 1000 characters."));
        await store.AddKidQuestionAsync(new KidQuestion
        {
            Id = Ids.New(), KidId = kidId, Text = clean, Context = string.IsNullOrWhiteSpace(context) ? null : context.Trim(), CreatedAt = clock.UtcNow
        }, ct);
        return Result.Success();
    }

    public async Task<Result> ReplyAsync(int mentorId, string questionId, string? text, CancellationToken ct = default)
    {
        var clean = (text ?? string.Empty).Trim();
        if (clean.Length is < 2 or > 1500)
            return Result.Failure(new Error(CommunityErrors.Invalid.Code, "Replies are 2 to 1500 characters."));
        var q = await store.GetKidQuestionAsync(questionId, ct);
        if (q is null)
            return Result.Failure(CommunityErrors.PostNotFound);

        q.Replies.Add(new MentorReply(mentorId, clean, clock.UtcNow));
        await store.SaveKidQuestionAsync(q, ct);

        if (services.GetService<INotificationService>() is { } notifications)
            await notifications.SendAsync(new NotificationRequest(q.KidId, "general", "A mentor answered your question",
                SafeText.Snippet(clean, 120), "/community/kids-corner"), ct);
        return Result.Success();
    }
}

using CpHub.Contracts;
using CpHub.Modules.Community.Domain;
using CpHub.Modules.Community.Web.ViewModels;
using CpHub.SharedKernel;
using Microsoft.Extensions.Options;

namespace CpHub.Modules.Community.Application;

internal sealed record FeedQuery(Viewer Viewer, string? Category, bool SavedOnly, string? Text, string? Tag, int Page, string? Message = null);

internal sealed class FeedHandler(ICommunityStore store, AuthorLookup authors, IClock clock, IOptions<CommunityOptions> options)
{
    public async Task<FeedPageVm> HandleAsync(FeedQuery q, CancellationToken ct = default)
    {
        var size = options.Value.PageSize;
        var page = Math.Max(1, q.Page);
        var category = Categories.LabelFor(q.Category);
        var savedBy = q.SavedOnly ? q.Viewer.UserId : null;
        var text = string.IsNullOrWhiteSpace(q.Text) ? null : q.Text.Trim();
        var tag = string.IsNullOrWhiteSpace(q.Tag) ? null : q.Tag.Trim().ToLowerInvariant();

        var posts = await store.QueryAsync(new PostFilter(category, null, savedBy, text, tag), (page - 1) * size, size + 1, ct);
        var shown = posts.Take(size).ToList();
        var users = await authors.GetAsync(shown.SelectMany(PostMapper.PeopleIn).Append(q.Viewer.UserId ?? 0).Where(id => id > 0), ct);
        var now = clock.UtcNow;

        var me = q.Viewer.UserId is int uid ? users[uid] : null;
        var composer = new ComposerVm(q.Viewer.IsMember, me?.DisplayName ?? "Guest", me?.Initials ?? "?", me?.Level, me?.Stage ?? 1);

        string Url(string? cat, bool saved, int p = 1, bool keepTag = true)
        {
            var parts = new List<string>();
            if (cat is not null) parts.Add($"category={cat}");
            if (saved) parts.Add("view=saved");
            if (text is not null) parts.Add($"q={Uri.EscapeDataString(text)}");
            if (keepTag && tag is not null) parts.Add($"tag={Uri.EscapeDataString(tag)}");
            if (p > 1) parts.Add($"page={p}");
            return "/community" + (parts.Count > 0 ? "?" + string.Join('&', parts) : string.Empty);
        }

        var menu = new List<FeedMenuItemVm> { new("all", "All posts", Url(null, false, keepTag: false), category is null && !q.SavedOnly && tag is null) };
        menu.AddRange(Categories.All.Select(c => new FeedMenuItemVm(c.Key, c.Label, Url(c.Key, false, keepTag: false), category == c.Label)));
        if (q.Viewer.IsMember)
            menu.Add(new FeedMenuItemVm("saved", "Saved", Url(null, true, keepTag: false), q.SavedOnly));

        var heading = q.SavedOnly ? "Saved posts" : tag is not null ? $"#{tag}" : category ?? "All posts";
        if (text is not null)
            heading = $"Results for \"{text}\"";

        return new FeedPageVm(composer, new FeedMenuVm(menu), shown.Select(p => PostMapper.Card(p, users, q.Viewer, now)).ToList(), text, heading,
            posts.Count > size ? Url(q.Category is null ? null : q.Category, q.SavedOnly, page + 1) : null, q.Message);
    }
}

internal sealed record PostPageQuery(Viewer Viewer, string PostId, bool CanModerate, string? Message = null, bool IsError = false);

internal sealed class PostPageHandler(ICommunityStore store, AuthorLookup authors, IClock clock)
{
    public async Task<Result<PostPageVm>> HandleAsync(PostPageQuery q, CancellationToken ct = default)
    {
        var post = await store.GetPostAsync(q.PostId, ct);
        if (post is null || post.IsDeleted || (q.Viewer.IsKid && !post.KidsVisible))
            return Result.Failure<PostPageVm>(CommunityErrors.PostNotFound);

        var users = await authors.GetAsync(PostMapper.PeopleIn(post), ct);
        var now = clock.UtcNow;
        var card = PostMapper.Card(post, users, q.Viewer, now);
        var answers = post.VisibleAnswers
            .OrderByDescending(a => a.Accepted)
            .ThenByDescending(a => a.HelpfulVoters.Count)
            .ThenBy(a => a.CreatedAt)
            .Select(a => PostMapper.Answer(post, a, users, q.Viewer, now))
            .ToList();

        return Result.Success(new PostPageVm(card, answers, post.Comments.Select(c => PostMapper.Comment(c, users, now)).ToList(),
            CanAnswer: q.Viewer.IsMember,
            CanToggleKids: q.Viewer.IsMember && (q.Viewer.UserId == post.AuthorId || q.Viewer.IsMentor),
            CanModerate: q.CanModerate,
            CanReport: q.Viewer.IsMember && q.Viewer.UserId != post.AuthorId,
            q.Message, q.IsError));
    }
}

/// <summary>Trending tags of the last N days (widget on community.side).</summary>
internal sealed class TrendingHandler(ICommunityStore store, IClock clock, IOptions<CommunityOptions> options)
{
    public async Task<TrendingVm> HandleAsync(int take = 6, CancellationToken ct = default)
    {
        var since = clock.UtcNow.AddDays(-options.Value.TrendingDays);
        var recent = await store.QueryAsync(new PostFilter(Since: since), 0, 500, ct);
        var tags = recent.SelectMany(p => p.Tags)
            .GroupBy(t => t)
            .Select(g => new TrendingTagVm(g.Key, g.Count(), $"/community?tag={Uri.EscapeDataString(g.Key)}"))
            .OrderByDescending(t => t.Count).ThenBy(t => t.Tag)
            .Take(take)
            .ToList();
        return new TrendingVm(tags);
    }
}

/// <summary>Kids corner: read-only kids-visible posts and the kid's own mentor questions (spec 8.6).</summary>
internal sealed class KidsCornerHandler(ICommunityStore store, AuthorLookup authors, IClock clock)
{
    public async Task<KidsCornerVm> HandleAsync(int kidId, bool justAsked, CancellationToken ct = default)
    {
        var posts = await store.QueryAsync(new PostFilter(KidsVisible: true), 0, 20, ct);
        var questions = await store.KidQuestionsAsync(kidId, false, ct);
        var users = await authors.GetAsync(posts.SelectMany(PostMapper.PeopleIn)
            .Concat(questions.SelectMany(q => q.Replies.Select(r => r.MentorId))).Append(kidId), ct);
        var now = clock.UtcNow;

        // Kids read only: no votes, no saving, no answers, and only mentor comments.
        var viewer = new Viewer(kidId, false, true);
        var cards = posts.Select(p => PostMapper.Card(p, users, viewer, now)).ToList();
        return new KidsCornerVm(cards, questions.Select(q => MentorQueueHandler.ToVm(q, users, now)).ToList(), CanAsk: true, justAsked);
    }
}

internal sealed class MentorQueueHandler(ICommunityStore store, AuthorLookup authors, IClock clock)
{
    public async Task<MentorQueueVm> HandleAsync(bool showAnswered, CancellationToken ct = default)
    {
        var questions = await store.KidQuestionsAsync(null, !showAnswered, ct);
        var reports = await store.OpenReportsAsync(ct);
        var users = await authors.GetAsync(questions.Select(q => q.KidId).Concat(questions.SelectMany(q => q.Replies.Select(r => r.MentorId))), ct);
        var now = clock.UtcNow;

        var reportRows = new List<ReportVm>();
        foreach (var r in reports)
        {
            var post = await store.GetPostAsync(r.PostId, ct);
            reportRows.Add(new ReportVm(r.Id, post?.Title ?? "(deleted)", r.AnswerId is null ? "Post" : "Answer", r.Reason,
                SafeText.RelativeAge(r.CreatedAt, now), $"/community/post/{r.PostId}"));
        }

        return new MentorQueueVm(questions.Select(q => ToVm(q, users, now)).ToList(), reportRows, showAnswered);
    }

    public static KidQuestionVm ToVm(KidQuestion q, IReadOnlyDictionary<int, UserSummary> users, DateTime now)
        => new(q.Id, users[q.KidId].DisplayName, q.Text, q.Context, SafeText.RelativeAge(q.CreatedAt, now),
            q.Replies.Select(r => new MentorReplyVm(users[r.MentorId].DisplayName, r.Text, SafeText.RelativeAge(r.At, now))).ToList());
}

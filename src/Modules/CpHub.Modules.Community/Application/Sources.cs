using CpHub.Contracts;
using CpHub.Modules.Community.Domain;

namespace CpHub.Modules.Community.Application;

/// <summary>Reports in the admin moderation queue. Approve = remove the reported post or answer; reject = dismiss.</summary>
internal sealed class ReportsModerationSource(ICommunityStore store) : IModerationSource
{
    public string Name => "Community reports";

    public async Task<IReadOnlyList<ModerationItem>> GetPendingAsync(CancellationToken ct = default)
    {
        var items = new List<ModerationItem>();
        foreach (var r in await store.OpenReportsAsync(ct))
        {
            var post = await store.GetPostAsync(r.PostId, ct);
            var target = r.AnswerId is null ? "post" : "answer";
            items.Add(new ModerationItem(r.Id, Name, post?.Title ?? "(deleted post)", $"Reported {target}: {r.Reason}", r.CreatedAt));
        }
        return items;
    }

    public async Task ResolveAsync(string id, ModerationDecision decision, CancellationToken ct = default)
    {
        var report = await store.GetReportAsync(id, ct);
        if (report is null || report.Resolved)
            return;

        if (decision.Approve && await store.GetPostAsync(report.PostId, ct) is { } post)
        {
            if (report.AnswerId is null)
                post.Remove();
            else
                post.RemoveAnswer(report.AnswerId);
            await store.SavePostAsync(post, ct);
        }

        // Every open report on the same target is settled by one decision.
        foreach (var other in (await store.OpenReportsAsync(ct)).Where(o => o.PostId == report.PostId && o.AnswerId == report.AnswerId))
        {
            other.Resolved = true;
            await store.SaveReportAsync(other, ct);
        }
    }
}

/// <summary>Community posts in global search (kind "post"; members only, kids are filtered out by Search).</summary>
internal sealed class PostSearchSource(ICommunityStore store) : ISearchSource
{
    public string Kind => "post";

    public async Task<IReadOnlyList<SearchHit>> SearchAsync(string text, int max, CancellationToken ct = default)
        => (await store.QueryAsync(new PostFilter(Text: text), 0, max, ct)).Select(Hit).ToList();

    internal static SearchHit Hit(Post p) => new("post", p.Title, $"/community/post/{p.Id}", SafeText.Snippet(p.BodyMd));
}

/// <summary>Kids-visible posts for kids (kind "kid-post", allowed by Search for kids). Empty for members to avoid duplicates.</summary>
internal sealed class KidPostSearchSource(ICommunityStore store, ICurrentUser currentUser) : ISearchSource
{
    public string Kind => "kid-post";

    public async Task<IReadOnlyList<SearchHit>> SearchAsync(string text, int max, CancellationToken ct = default)
    {
        if (!currentUser.IsKid)
            return [];
        return (await store.QueryAsync(new PostFilter(KidsVisible: true, Text: text), 0, max, ct))
            .Select(p => PostSearchSource.Hit(p) with { Kind = "kid-post" })
            .ToList();
    }
}

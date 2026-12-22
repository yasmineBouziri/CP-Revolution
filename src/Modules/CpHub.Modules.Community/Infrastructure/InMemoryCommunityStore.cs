using System.Collections.Concurrent;
using CpHub.Modules.Community.Application;
using CpHub.Modules.Community.Domain;

namespace CpHub.Modules.Community.Infrastructure;

/// <summary>
/// In-memory community store with the same shape as the Mongo collections (community_posts with nested answers,
/// community_reports, community_kid_questions). One lock: posts are mutated in place by the domain methods.
/// </summary>
internal sealed class InMemoryCommunityStore : ICommunityStore
{
    private readonly ConcurrentDictionary<string, Post> _posts = new();
    private readonly ConcurrentDictionary<string, Report> _reports = new();
    private readonly ConcurrentDictionary<string, KidQuestion> _questions = new();
    private readonly Lock _gate = new();

    public Task<Post?> GetPostAsync(string id, CancellationToken ct = default) => Task.FromResult(_posts.GetValueOrDefault(id));

    public Task<Post?> FindByProblemKeyAsync(string urlKey, CancellationToken ct = default)
        => Task.FromResult(_posts.Values.FirstOrDefault(p => !p.IsDeleted && p.Problem?.UrlKey == urlKey));

    public Task<IReadOnlyList<Post>> QueryAsync(PostFilter f, int skip, int take, CancellationToken ct = default)
    {
        IEnumerable<Post> q = _posts.Values.Where(p => !p.IsDeleted);
        if (f.Category is not null) q = q.Where(p => p.Category == f.Category);
        if (f.KidsVisible is bool kv) q = q.Where(p => p.KidsVisible == kv);
        if (f.SavedBy is int u) q = q.Where(p => p.SavedBy.Contains(u));
        if (f.Tag is not null) q = q.Where(p => p.Tags.Contains(f.Tag));
        if (f.Since is DateTime since) q = q.Where(p => p.CreatedAt >= since);
        if (f.Text is not null)
        {
            // Stand-in for the Mongo text index on title and bodyMd: every word must appear.
            var words = f.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            q = q.Where(p => words.All(w => p.Title.Contains(w, StringComparison.OrdinalIgnoreCase) ||
                                            p.BodyMd.Contains(w, StringComparison.OrdinalIgnoreCase) ||
                                            p.Tags.Contains(w.ToLowerInvariant())));
        }
        IReadOnlyList<Post> page = q.OrderByDescending(p => p.CreatedAt).Skip(skip).Take(take).ToList();
        return Task.FromResult(page);
    }

    public Task AddPostAsync(Post post, CancellationToken ct = default)
    {
        lock (_gate)
        {
            // Unique sparse index on problem.urlKey.
            if (post.Problem is not null && _posts.Values.Any(p => !p.IsDeleted && p.Problem?.UrlKey == post.Problem.UrlKey))
                throw new InvalidOperationException("Duplicate problem.urlKey");
            _posts[post.Id] = post;
        }
        return Task.CompletedTask;
    }

    public Task SavePostAsync(Post post, CancellationToken ct = default)
    {
        _posts[post.Id] = post;
        return Task.CompletedTask;
    }

    public Task AddReportAsync(Report report, CancellationToken ct = default) { _reports[report.Id] = report; return Task.CompletedTask; }

    public Task<IReadOnlyList<Report>> OpenReportsAsync(CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<Report>>(_reports.Values.Where(r => !r.Resolved).OrderBy(r => r.CreatedAt).ToList());

    public Task<Report?> GetReportAsync(string id, CancellationToken ct = default) => Task.FromResult(_reports.GetValueOrDefault(id));

    public Task SaveReportAsync(Report report, CancellationToken ct = default) { _reports[report.Id] = report; return Task.CompletedTask; }

    public Task AddKidQuestionAsync(KidQuestion question, CancellationToken ct = default) { _questions[question.Id] = question; return Task.CompletedTask; }

    public Task<KidQuestion?> GetKidQuestionAsync(string id, CancellationToken ct = default) => Task.FromResult(_questions.GetValueOrDefault(id));

    public Task<IReadOnlyList<KidQuestion>> KidQuestionsAsync(int? kidId, bool unansweredOnly, CancellationToken ct = default)
    {
        IEnumerable<KidQuestion> q = _questions.Values;
        if (kidId is int k) q = q.Where(x => x.KidId == k);
        if (unansweredOnly) q = q.Where(x => !x.IsAnswered);
        IReadOnlyList<KidQuestion> list = (kidId is null ? q.OrderBy(x => x.CreatedAt) : q.OrderByDescending(x => x.CreatedAt)).ToList();
        return Task.FromResult(list);
    }

    public Task SaveKidQuestionAsync(KidQuestion question, CancellationToken ct = default) { _questions[question.Id] = question; return Task.CompletedTask; }
}

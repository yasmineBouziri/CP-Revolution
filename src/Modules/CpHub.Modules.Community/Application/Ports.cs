using CpHub.Modules.Community.Domain;

namespace CpHub.Modules.Community.Application;

/// <summary>
/// The community store port (spec 3.5: "a port where the store may change, such as the Mongo-based community store").
/// In memory now; a MongoDB implementation (text index on title/bodyMd, unique sparse problem.urlKey) replaces it.
/// </summary>
internal interface ICommunityStore
{
    Task<Post?> GetPostAsync(string id, CancellationToken ct = default);
    Task<Post?> FindByProblemKeyAsync(string urlKey, CancellationToken ct = default);
    /// <summary>Non-deleted posts, newest first, filtered and paged.</summary>
    Task<IReadOnlyList<Post>> QueryAsync(PostFilter filter, int skip, int take, CancellationToken ct = default);
    Task AddPostAsync(Post post, CancellationToken ct = default);
    Task SavePostAsync(Post post, CancellationToken ct = default);

    Task AddReportAsync(Report report, CancellationToken ct = default);
    Task<IReadOnlyList<Report>> OpenReportsAsync(CancellationToken ct = default);
    Task<Report?> GetReportAsync(string id, CancellationToken ct = default);
    Task SaveReportAsync(Report report, CancellationToken ct = default);

    Task AddKidQuestionAsync(KidQuestion question, CancellationToken ct = default);
    Task<KidQuestion?> GetKidQuestionAsync(string id, CancellationToken ct = default);
    Task<IReadOnlyList<KidQuestion>> KidQuestionsAsync(int? kidId, bool unansweredOnly, CancellationToken ct = default);
    Task SaveKidQuestionAsync(KidQuestion question, CancellationToken ct = default);
}

/// <summary>Feed filter. Null fields mean "any".</summary>
internal sealed record PostFilter(string? Category = null, bool? KidsVisible = null, int? SavedBy = null, string? Text = null,
    string? Tag = null, DateTime? Since = null);

public sealed class CommunityOptions
{
    public const string Section = "Modules:Community";

    public int PageSize { get; set; } = 10;
    public int TrendingDays { get; set; } = 14;
    public int MaxTitle { get; set; } = 150;
    public int MaxBody { get; set; } = 8000;
    public int MaxCode { get; set; } = 8000;
    public bool SeedDemo { get; set; }
}

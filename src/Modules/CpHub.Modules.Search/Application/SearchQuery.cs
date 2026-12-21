using CpHub.Contracts;
using CpHub.Modules.Search.Web;
using CpHub.Modules.Search.Web.ViewModels;
using Microsoft.Extensions.Logging;

namespace CpHub.Modules.Search.Application;

internal sealed record SearchQuery(string? Text, int MaxPerSource = 8);

/// <summary>
/// Aggregates all registered <see cref="ISearchSource"/> implementations,
/// skips and logs failing sources, and enforces kid visibility (spec 6.2).
/// </summary>
internal sealed class SearchHandler(
    IEnumerable<ISearchSource> sources,
    ICurrentUser currentUser,
    ILogger<SearchHandler> logger) : ISearchPages
{
    private static readonly HashSet<string> KidSafeKinds = new(StringComparer.OrdinalIgnoreCase)
    {
        "kids",
        "quest",
        "kid-post"
    };

    private static readonly Dictionary<string, (string Label, int Order)> KindMeta = new(StringComparer.OrdinalIgnoreCase)
    {
        ["topic"] = ("Topics & Lessons", 1),
        ["lesson"] = ("Lessons", 2),
        ["problem"] = ("Practice Problems", 3),
        ["post"] = ("Community Posts", 4),
        ["resource"] = ("Resources", 5),
        ["kids"] = ("Kids Adventure", 6),
        ["quest"] = ("Kids Quests", 7)
    };

    public Task<SearchResultsVm> SearchAsync(string? query, CancellationToken ct = default)
        => HandleAsync(new SearchQuery(query), ct);

    public async Task<SearchResultsVm> HandleAsync(SearchQuery query, CancellationToken ct = default)
    {
        var term = (query.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(term))
        {
            return new SearchResultsVm(string.Empty, [], 0, currentUser.IsKid);
        }

        var maxPerSource = Math.Clamp(query.MaxPerSource, 1, 25);
        var isKid = currentUser.IsKid;
        var allHits = new List<SearchHit>();

        foreach (var source in sources)
        {
            if (isKid && !IsKidSafeKind(source.Kind))
                continue;

            try
            {
                var hits = await source.SearchAsync(term, maxPerSource, ct);
                foreach (var hit in hits)
                {
                    if (!isKid || IsKidSafeKind(hit.Kind))
                        allHits.Add(hit);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Search source '{Kind}' failed for query '{Query}' and was skipped.", source.Kind, term);
            }
        }

        var groups = allHits
            .GroupBy(h => h.Kind, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var key = g.Key.ToLowerInvariant();
                var (label, order) = KindMeta.TryGetValue(key, out var meta)
                    ? meta
                    : (char.ToUpperInvariant(key[0]) + key[1..], 99);

                var items = g
                    .Select(h => new SearchHitVm(h.Kind, h.Title, h.Url, h.Snippet))
                    .ToList();

                return (Order: order, Group: new SearchGroupVm(key, label, items));
            })
            .OrderBy(x => x.Order)
            .ThenBy(x => x.Group.Label, StringComparer.Ordinal)
            .Select(x => x.Group)
            .ToList();

        var totalCount = groups.Sum(g => g.Hits.Count);
        return new SearchResultsVm(term, groups, totalCount, isKid);
    }

    private static bool IsKidSafeKind(string? kind)
        => !string.IsNullOrWhiteSpace(kind) && KidSafeKinds.Contains(kind.Trim());
}

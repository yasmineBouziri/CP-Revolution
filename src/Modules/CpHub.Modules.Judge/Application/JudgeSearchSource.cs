using CpHub.Contracts;

namespace CpHub.Modules.Judge.Application;

/// <summary>Lets the Search module find published problems (<see cref="ISearchSource"/>).</summary>
internal sealed class JudgeSearchSource(IJudgeRepository repository) : ISearchSource
{
    public string Kind => "problem";

    public async Task<IReadOnlyList<SearchHit>> SearchAsync(string text, int max, CancellationToken ct = default)
    {
        var matches = await repository.GetPublishedProblemsAsync(text, null, max, ct);
        return matches
            .Select(p => new SearchHit(
                Kind,
                p.Title,
                $"/practice/{p.Slug}",
                p.Statement.Length > 120 ? p.Statement[..117] + "..." : p.Statement))
            .ToList();
    }
}

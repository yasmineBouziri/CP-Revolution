using CpHub.Contracts;

namespace CpHub.Modules.Judge.Application;

/// <summary>What other modules see: the public <see cref="IProblemCatalog"/> contract.</summary>
internal sealed class ProblemCatalogService(IJudgeRepository repository) : IProblemCatalog
{
    public async Task<ProblemInfo?> GetAsync(int problemId, CancellationToken ct = default)
    {
        var problem = await repository.GetProblemByIdAsync(problemId, ct);
        return problem is null
            ? null
            : new ProblemInfo(problem.Id, problem.Slug, problem.Title, problem.Difficulty, problem.TopicIds);
    }

    public async Task<IReadOnlyList<ProblemInfo>> SearchAsync(string text, int max, CancellationToken ct = default)
    {
        var problems = await repository.GetPublishedProblemsAsync(text, null, max, ct);
        return problems
            .Select(p => new ProblemInfo(p.Id, p.Slug, p.Title, p.Difficulty, p.TopicIds))
            .ToList();
    }
}

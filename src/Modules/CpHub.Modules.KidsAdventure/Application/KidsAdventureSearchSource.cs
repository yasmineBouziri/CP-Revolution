using CpHub.Contracts;

namespace CpHub.Modules.KidsAdventure.Application;

/// <summary>
/// Exposes kid-safe quests, village lessons, and training letters to the Search module (<see cref="ISearchSource"/>).
/// </summary>
internal sealed class KidsAdventureSearchSource(IAdventureCatalog catalog) : ISearchSource
{
    public string Kind => "kids";

    public Task<IReadOnlyList<SearchHit>> SearchAsync(string text, int max, CancellationToken ct = default)
    {
        var term = (text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(term) || max <= 0)
            return Task.FromResult<IReadOnlyList<SearchHit>>([]);

        var hits = new List<SearchHit>();

        foreach (var quest in catalog.GetAllQuests())
        {
            if (Matches(term, quest.StoryTitle, quest.ManuscriptTitle, quest.Manuscript.Summary, quest.ToolboxCard.ConceptTag, quest.Slug))
            {
                hits.Add(new SearchHit(
                    Kind,
                    quest.StoryTitle,
                    $"/kids/quest/{quest.Slug}",
                    Truncate(quest.Manuscript.Summary)));
                if (hits.Count >= max) return Task.FromResult<IReadOnlyList<SearchHit>>(hits);
            }
        }

        foreach (var lesson in catalog.GetVillageLessons())
        {
            if (Matches(term, lesson.Title, lesson.Subtitle, lesson.ConceptBadge, lesson.StoryIntro))
            {
                hits.Add(new SearchHit(
                    Kind,
                    $"Village Lesson: {lesson.Title}",
                    "/kids/village",
                    Truncate(lesson.Subtitle)));
                if (hits.Count >= max) return Task.FromResult<IReadOnlyList<SearchHit>>(hits);
            }
        }

        foreach (var training in catalog.GetTrainingProblems())
        {
            if (Matches(term, training.ProblemTitle, training.ProblemPrompt, training.Slug))
            {
                hits.Add(new SearchHit(
                    Kind,
                    $"Training Hall: {training.ProblemTitle}",
                    $"/kids/training?slug={training.Slug}",
                    Truncate(training.ProblemPrompt)));
                if (hits.Count >= max) return Task.FromResult<IReadOnlyList<SearchHit>>(hits);
            }
        }

        return Task.FromResult<IReadOnlyList<SearchHit>>(hits);
    }

    private static bool Matches(string term, params string?[] fields)
        => fields.Any(f => !string.IsNullOrWhiteSpace(f) && f.Contains(term, StringComparison.OrdinalIgnoreCase));

    private static string? Truncate(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        return text.Length > 120 ? text[..117] + "..." : text;
    }
}

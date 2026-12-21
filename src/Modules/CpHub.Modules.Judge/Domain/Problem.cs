using CpHub.SharedKernel;

namespace CpHub.Modules.Judge.Domain;

/// <summary>
/// Maps to jdg_problems + jdg_problem_topics (spec section 7.4).
/// </summary>
internal sealed class Problem : Entity
{
    public string Slug { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string Statement { get; private set; } = string.Empty;
    public string TopicName { get; private set; } = string.Empty;
    public int TimeLimitMs { get; private set; } = 1000;
    public int MemoryLimitMb { get; private set; } = 256;
    public ProblemKind Kind { get; private set; } = ProblemKind.Standard;
    public int Difficulty { get; private set; } = 1;
    public bool IsPublished { get; private set; } = true;
    public string ExampleInput { get; private set; } = string.Empty;
    public string ExampleOutput { get; private set; } = string.Empty;
    public IReadOnlyList<string> Hints { get; private set; } = [];
    public IReadOnlyList<int> TopicIds { get; private set; } = [];

    private Problem() { }

    public Problem(
        int id,
        string slug,
        string title,
        string statement,
        string topicName,
        int difficulty,
        int timeLimitMs,
        int memoryLimitMb,
        ProblemKind kind,
        bool isPublished,
        string exampleInput,
        string exampleOutput,
        IReadOnlyList<string> hints,
        IReadOnlyList<int> topicIds,
        DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(slug))
            throw new ArgumentException("Problem slug is required.", nameof(slug));
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Problem title is required.", nameof(title));

        Id = id;
        Slug = slug.Trim().ToLowerInvariant();
        Title = title.Trim();
        Statement = statement;
        TopicName = topicName;
        Difficulty = Math.Clamp(difficulty, 1, 5);
        TimeLimitMs = timeLimitMs > 0 ? timeLimitMs : 1000;
        MemoryLimitMb = memoryLimitMb > 0 ? memoryLimitMb : 256;
        Kind = kind;
        IsPublished = isPublished;
        ExampleInput = exampleInput;
        ExampleOutput = exampleOutput;
        Hints = hints;
        TopicIds = topicIds;
        CreatedAt = utcNow;
        UpdatedAt = utcNow;
    }
}

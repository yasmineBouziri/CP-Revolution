namespace CpHub.Contracts;

// Identity
public sealed record UserSummary(int Id, string DisplayName, string Initials, LevelKey? Level, int Stage, string Role);

// Curriculum
public sealed record TopicInfo(int Id, string Name, string Slug, TopicTier Tier, LevelKey Level, int Stage);
public sealed record LearnerLevel(LevelKey Level, int Stage);

// Judge
public sealed record ProblemInfo(int Id, string Slug, string Title, int Difficulty, IReadOnlyList<int> TopicIds);
public sealed record SubmitRequest(int UserId, int ProblemId, string SourceCode, string Language = "cpp");
public sealed record RunRequest(string SourceCode, string Input, int TimeLimitMs = 2000, string Language = "cpp");
public sealed record TestResult(string Name, Verdict Verdict, int TimeMs, bool Hidden);
public sealed record SubmissionResult(
    int SubmissionId, Verdict Verdict, int TimeMs, int TestsPassed, int TestsTotal,
    IReadOnlyList<TestResult> Tests, IReadOnlyList<string> Events);   // Events = kids harness log
public sealed record RunResult(Verdict Verdict, string Output, string? CompileLog, int TimeMs);

// Notebook
public sealed record SavedItem(SavedItemKind Kind, string RefId, string Title, string Link);
public sealed record NoteInfo(int LessonId, string Text);

// Notifications
public sealed record NotificationRequest(int UserId, string Type, string Title, string Body, string? Link = null);

// Admin and Search
public sealed record ModerationItem(string Id, string Source, string Title, string Summary, DateTime CreatedAtUtc);
public sealed record ModerationDecision(bool Approve, string? Note);
public sealed record SearchHit(string Kind, string Title, string Url, string? Snippet);

// Calendar and Progress adapters
public sealed record ContestInfo(string ExternalId, string Title, DateTime StartUtc, DateTime EndUtc, string Url, EventMode Mode);
public sealed record ExternalSubmission(string ExternalId, string ProblemKey, DateTime SubmittedAtUtc);

// Widget slots
public sealed record WidgetContext(int? UserId, bool IsKid, IReadOnlyDictionary<string, string>? Args = null);
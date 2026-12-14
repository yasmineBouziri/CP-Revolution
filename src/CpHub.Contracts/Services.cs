using CpHub.SharedKernel;

namespace CpHub.Contracts;

// Identity
public interface ICurrentUser
{
    int? UserId { get; }
    bool IsKid { get; }
    LevelKey? Level { get; }
    bool IsInRole(string role);
}
public interface IUserDirectory
{
    Task<UserSummary?> GetAsync(int userId, CancellationToken ct = default);
    Task<IReadOnlyList<UserSummary>> GetManyAsync(IEnumerable<int> ids, CancellationToken ct = default);
}

// Curriculum
public interface ITopicCatalog
{
    Task<IReadOnlyList<TopicInfo>> GetAllAsync(CancellationToken ct = default);
    Task<TopicInfo?> GetAsync(int topicId, CancellationToken ct = default);
}
public interface ILearnerLevel
{
    Task<LearnerLevel?> GetAsync(int userId, CancellationToken ct = default);
}

// Judge
public interface IProblemCatalog
{
    Task<ProblemInfo?> GetAsync(int problemId, CancellationToken ct = default);
    Task<IReadOnlyList<ProblemInfo>> SearchAsync(string text, int max, CancellationToken ct = default);
}
public interface IJudgeService
{
    Task<SubmissionResult> SubmitAsync(SubmitRequest request, CancellationToken ct = default);
    Task<RunResult> RunAsync(RunRequest request, CancellationToken ct = default);
    Task<SubmissionResult?> GetResultAsync(int submissionId, CancellationToken ct = default);
}

// Notebook, Progress, Notifications
public interface INotebookService
{
    Task SaveAsync(int userId, SavedItem item, CancellationToken ct = default);
    Task<IReadOnlyList<NoteInfo>> NotesForLessonAsync(int userId, int lessonId, CancellationToken ct = default);
}
public interface IActivityRecorder
{
    Task RecordAsync(int userId, string kind, string key, int points, CancellationToken ct = default);
}
public interface INotificationService
{
    Task SendAsync(NotificationRequest request, CancellationToken ct = default);
}

// Admin and Search: each module implements these, Admin and Search aggregate them
public interface IModerationSource
{
    string Name { get; }
    Task<IReadOnlyList<ModerationItem>> GetPendingAsync(CancellationToken ct = default);
    Task ResolveAsync(string id, ModerationDecision decision, CancellationToken ct = default);
}
public interface ISearchSource
{
    string Kind { get; }
    Task<IReadOnlyList<SearchHit>> SearchAsync(string text, int max, CancellationToken ct = default);
}

// Adapters for Calendar and Progress
public interface IContestSource
{
    Task<IReadOnlyList<ContestInfo>> GetUpcomingAsync(CancellationToken ct = default);
}
public interface ISubmissionSource
{
    Task<IReadOnlyList<ExternalSubmission>> GetAcceptedAsync(string handle, CancellationToken ct = default);
}

// Widget slots: the module provides data, the theme provides markup
public interface IWidgetProvider
{
    string Slot { get; }
    string ViewComponent { get; }
    int Order { get; }
    object? Model(WidgetContext context);
}

// Events
public interface IEventBus
{
    Task PublishAsync<T>(T @event, CancellationToken ct = default) where T : IDomainEvent;
}
public interface IEventHandler<in T> where T : IDomainEvent
{
    Task HandleAsync(T @event, CancellationToken ct = default);
}
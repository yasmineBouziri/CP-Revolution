using CpHub.SharedKernel;

namespace CpHub.Contracts;

public abstract record DomainEvent : IDomainEvent
{
    public DateTime OccurredAtUtc { get; init; } = DateTime.UtcNow;
}

// Identity
public sealed record UserRegistered(int UserId, bool IsKid) : DomainEvent;
public sealed record ParentConsentGranted(int UserId) : DomainEvent;

// Placement
public sealed record TopicResult(int TopicId, Mastery Mastery, decimal Score);
public sealed record PlacementCompleted(int UserId, LevelKey Level, int Stage, IReadOnlyList<TopicResult> TopicResults) : DomainEvent;

// Curriculum
public sealed record StageChanged(int UserId, LevelKey Level, int Stage) : DomainEvent;
public sealed record LessonCompleted(int UserId, int LessonId) : DomainEvent;

// Judge and Kids
public sealed record ProblemSolved(int UserId, int ProblemId) : DomainEvent;
public sealed record QuestCompleted(int UserId, int QuestId, int Stars) : DomainEvent;

// Community
public sealed record AnswerPosted(int PostAuthorId, int AnswerAuthorId, string PostId) : DomainEvent;
public sealed record AnswerAccepted(int AnswerAuthorId, string PostId) : DomainEvent;

// Resources
public sealed record ResourceApproved(int UploaderId, int ResourceId) : DomainEvent;
public sealed record ResourceRejected(int UploaderId, int ResourceId, string? Note) : DomainEvent;

// Calendar
public sealed record RegistrationCreated(int UserId, int EventId, DateTime EventStartUtc) : DomainEvent;
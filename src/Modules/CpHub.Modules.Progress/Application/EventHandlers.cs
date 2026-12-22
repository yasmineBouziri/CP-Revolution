using CpHub.Contracts;
using CpHub.Modules.Progress.Domain;
using Microsoft.Extensions.Options;

namespace CpHub.Modules.Progress.Application;

/// <summary>Turns platform events into activities (spec 6.3). Each key is unique, so a replayed event counts once.</summary>
internal sealed class ProgressEventHandlers(ActivityRecorder recorder, IOptions<ProgressOptions> options) :
    IEventHandler<ProblemSolved>,
    IEventHandler<LessonCompleted>,
    IEventHandler<QuestCompleted>,
    IEventHandler<AnswerAccepted>,
    IEventHandler<RegistrationCreated>
{
    private ProgressOptions O => options.Value;

    public Task HandleAsync(ProblemSolved e, CancellationToken ct = default)
        => recorder.RecordAsync(e.UserId, ActivityKinds.ProblemSolved, $"problem:{e.ProblemId}", O.PointsProblemSolved, ct);

    public Task HandleAsync(LessonCompleted e, CancellationToken ct = default)
        => recorder.RecordAsync(e.UserId, ActivityKinds.LessonCompleted, $"lesson:{e.LessonId}", O.PointsLessonCompleted, ct);

    public Task HandleAsync(QuestCompleted e, CancellationToken ct = default)
        => recorder.RecordAsync(e.UserId, ActivityKinds.QuestCompleted, $"quest:{e.QuestId}",
            O.PointsQuestCompleted + O.PointsPerQuestStar * Math.Clamp(e.Stars, 0, 3), ct);

    public Task HandleAsync(AnswerAccepted e, CancellationToken ct = default)
        => recorder.RecordAsync(e.AnswerAuthorId, ActivityKinds.AnswerAccepted, $"answer:{e.PostId}", O.PointsAnswerAccepted, ct);

    // Counts for the "first contest" badge only: no points, and it never moves the streak.
    public Task HandleAsync(RegistrationCreated e, CancellationToken ct = default)
        => recorder.RecordAsync(e.UserId, ActivityKinds.EventRegistration, $"event:{e.EventId}", 0, ct);
}

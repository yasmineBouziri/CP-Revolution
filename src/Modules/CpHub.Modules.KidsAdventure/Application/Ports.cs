using CpHub.Contracts;
using CpHub.Modules.KidsAdventure.Domain;

namespace CpHub.Modules.KidsAdventure.Application;

public interface IAdventureCatalog
{
    IReadOnlyList<IntroBeat> GetIntroBeats();
    IReadOnlyList<WorldPlace> GetPlaces();
    IReadOnlyList<CompanionBio> GetCompanions();
    IReadOnlyList<QuestDefinition> GetAllQuests();
    IReadOnlyList<QuestDefinition> GetQuestsForPlace(int placeId);
    QuestDefinition? GetQuestBySlug(string slug);
    QuestDefinition? GetQuestById(int questId);
    IReadOnlyList<VillageLessonDefinition> GetVillageLessons();
    IReadOnlyList<TrainingProblemDefinition> GetTrainingProblems();
    TrainingProblemDefinition? GetTrainingProblem(string slug);
    IReadOnlyList<CourseTrialDefinition> GetCourseTrials();
    CourseTrialDefinition? GetCourseTrial(string placeSlug);
    CourseTrialDefinition? GetCourseTrialByPlaceId(int placeId);
}

public interface IKidsRepository
{
    Task<KidAdventureProfile> GetOrCreateProfileAsync(int userId, CancellationToken ct = default);
    Task SaveProfileAsync(KidAdventureProfile profile, CancellationToken ct = default);

    Task<IReadOnlyList<QuestProgressRecord>> GetProgressAsync(int userId, CancellationToken ct = default);
    Task<QuestProgressRecord?> GetQuestProgressAsync(int userId, int questId, CancellationToken ct = default);
    Task UpsertQuestProgressAsync(QuestProgressRecord record, CancellationToken ct = default);

    Task<IReadOnlyList<CourseTrialProgressRecord>> GetTrialProgressAsync(int userId, CancellationToken ct = default);
    Task<CourseTrialProgressRecord?> GetCourseTrialProgressAsync(int userId, int placeId, CancellationToken ct = default);
    Task UpsertCourseTrialProgressAsync(CourseTrialProgressRecord record, CancellationToken ct = default);

    Task<IReadOnlyList<KidNote>> GetNotesAsync(int userId, CancellationToken ct = default);
    Task<KidNote?> GetNoteAsync(int userId, int questId, CancellationToken ct = default);
    Task<KidNote> UpsertNoteAsync(int userId, int questId, string text, DateTime utcNow, CancellationToken ct = default);

    Task<IReadOnlyList<KidMentorQuestion>> GetMentorQuestionsAsync(int userId, CancellationToken ct = default);
    Task<KidMentorQuestion> AddMentorQuestionAsync(
        int userId, string? questSlug, string? questTitle, string questionText, DateTime utcNow, CancellationToken ct = default);

    Task<IReadOnlyList<KidCommunityPostRecord>> GetCommunityPostsAsync(CancellationToken ct = default);
    Task<KidCommunityPostRecord> AddCommunityPostAsync(
        int userId, string authorName, string authorInitials, string category, string title, string body, string? codeSnippet, DateTime utcNow, CancellationToken ct = default);
}

public sealed record SpellTestOutcome(string Name, bool Passed, bool Hidden, string Message);

public sealed record SpellEvaluationOutcome(
    bool Passed,
    bool UsedLiveJudge,
    IReadOnlyList<SpellTestOutcome> Tests,
    int LitLanternCount,
    string FeedbackTitle);

public sealed record TrainingRunOutcome(
    bool Passed,
    bool UsedLiveJudge,
    string Output,
    string FeedbackTitle,
    string FeedbackBody,
    IReadOnlyList<TestResult>? Tests = null);

public interface IKidsJudgeAdapter
{
    Task<SpellEvaluationOutcome> EvaluateSpellAsync(
        QuestDefinition quest, string answerValue, CancellationToken ct = default);

    Task<TrainingRunOutcome> EvaluateTrainingAsync(
        int userId, TrainingProblemDefinition problem, string sourceCode, bool isSubmit, CancellationToken ct = default);

    Task<TrainingRunOutcome> EvaluateCourseTrialProblemAsync(
        CourseTrialItem item, string sourceCode, CancellationToken ct = default);
}

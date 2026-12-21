using CpHub.Modules.KidsAdventure.Application;
using CpHub.Modules.KidsAdventure.Domain;
using CpHub.Modules.KidsAdventure.Web.ViewModels;
using CpHub.SharedKernel;

namespace CpHub.Modules.KidsAdventure.Web;

public interface IKidsAdventurePages
{
    Task<WorldMapVm> GetWorldMapAsync(int userId, string? selectedPlaceSlug = null, CancellationToken ct = default);
    Task<IntroStoryVm> GetIntroAsync(int userId, CancellationToken ct = default);
    Task MarkIntroSeenAsync(int userId, CancellationToken ct = default);
    Task<Result<QuestSceneVm>> GetSceneAsync(int userId, string slug, CancellationToken ct = default);
    Task<Result<ManuscriptPageVm>> GetManuscriptAsync(int userId, string slug, string? review = null, CancellationToken ct = default);
    Task<Result<KidNote>> SaveNoteAsync(int userId, string slug, string text, CancellationToken ct = default);
    Task<Result<QuestPuzzleVm>> GetPuzzleAsync(int userId, string slug, CancellationToken ct = default);
    Task<(bool Passed, string Message)> CheckPuzzleAsync(string slug, int selectedIndex, int? questionIndex = null);
    Task<Result<QuestSpellVm>> GetSpellAsync(int userId, string slug, bool retake = false, CancellationToken ct = default);
    Task<Result<QuestSpellVm>> RunSpellAsync(int userId, string slug, string answerValue, CancellationToken ct = default);
    Task<Result<QuestSpellVm>> RevealHintAsync(int userId, string slug, string tier, CancellationToken ct = default);
    Task<Result<QuestSpellVm>> SolveRiddleAsync(int userId, string slug, int selectedIndex, CancellationToken ct = default);
    Task<BackpackVm> GetBackpackAsync(int userId, CancellationToken ct = default);
    Task<VillageVm> GetVillageAsync(int userId, CancellationToken ct = default);
    Task<TrainingHallVm> GetTrainingHallAsync(int userId, string? selectedSlug = null, CancellationToken ct = default);
    Task<TrainingRunOutcome> RunTrainingAsync(int userId, string slug, string sourceCode, string customInput, CancellationToken ct = default);
    Task<TrainingRunOutcome> SubmitTrainingAsync(int userId, string slug, string sourceCode, CancellationToken ct = default);
    Task<KidsCommunityVm> GetCommunityAsync(int userId, string? category = null, bool posted = false, CancellationToken ct = default);
    Task<KidsCommunityVm> CreateCommunityPostAsync(int userId, string category, string title, string body, string? codeSnippet, CancellationToken ct = default);
    Task<AskMentorVm> GetAskMentorAsync(int userId, bool posted = false, string? question = null, CancellationToken ct = default);
    Task<AskMentorVm> SubmitMentorQuestionAsync(int userId, string? questSlug, string? question, CancellationToken ct = default);
    Task<Result<CourseTrialPageVm>> GetCourseTrialAsync(int userId, string placeSlug, bool retake = false, CancellationToken ct = default);
    Task<TrainingRunOutcome> RunCourseTrialProblemAsync(
        int userId, string placeSlug, string variantId, string itemId, string sourceCode, string customInput, CancellationToken ct = default);
    Task<Result<CourseTrialPageVm>> SubmitCourseTrialAsync(
        int userId,
        string placeSlug,
        string? variantId,
        IReadOnlyDictionary<string, string> quizAnswers,
        IReadOnlyDictionary<string, string[]> blankAnswers,
        IReadOnlyDictionary<string, string> codeAnswers,
        CancellationToken ct = default);
    Task<Result<CourseTransitionStoryVm>> GetCourseTransitionStoryAsync(
        int userId, string placeSlug, bool justUnlocked = false, CancellationToken ct = default);
}

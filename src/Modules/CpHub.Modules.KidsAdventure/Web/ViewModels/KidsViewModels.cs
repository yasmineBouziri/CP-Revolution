using CpHub.Modules.KidsAdventure.Domain;
using CpHub.UiKit.ViewModels;

namespace CpHub.Modules.KidsAdventure.Web.ViewModels;

public sealed record KidsStatusBannerVm(
    int Stars,
    int Lives,
    int MaxLives,
    int HopeLight,
    int HopeLightGoal,
    bool ZitounaUnlocked);

public sealed record WorldPlaceNodeVm(
    int Id,
    int Order,
    string Slug,
    string Title,
    string Subtitle,
    PlaceKind Kind,
    bool IsCurrent,
    bool IsUnlocked,
    bool IsCompleted,
    string CompanionMascot,
    string? Url,
    bool IsActiveObjective = false);

public sealed record QuestRowVm(
    int Id,
    int Order,
    string Slug,
    string StoryTitle,
    string StatusLabel,
    string StateKey, // done | next | locked
    int Stars,
    bool IsBoss,
    string? Url);

public sealed record CompanionCardVm(
    string Key,
    string Name,
    string Role,
    string JoinNote,
    bool IsUnlocked);

public sealed record CourseTrialSummaryVm(
    int PlaceId,
    string PlaceSlug,
    string TrialTitle,
    string FormatBadge,
    bool IsUnlocked,
    bool IsPassed,
    int BestScore,
    int TotalPoints,
    int Attempts,
    string? TrialUrl,
    string? StoryUrl);

public sealed record WorldMapVm(
    KidsStatusBannerVm Status,
    bool ShowIntroPrompt,
    IReadOnlyList<WorldPlaceNodeVm> Places,
    int CurrentPlaceOrder,
    string CurrentPlaceTitle,
    IReadOnlyList<QuestRowVm> CurrentPlaceQuests,
    bool TrainingHallUnlocked,
    string TrainingHallNote,
    IReadOnlyList<CompanionCardVm> Party,
    string PartySummary,
    CourseTrialSummaryVm? CurrentCourseTrial = null,
    string? CurrentPlaceSlug = null);

public sealed record IntroStoryVm(
    KidsStatusBannerVm Status,
    IReadOnlyList<IntroBeat> Beats);

public sealed record QuestSceneVm(
    KidsStatusBannerVm Status,
    int QuestId,
    string Slug,
    string StoryTitle,
    int ManuscriptPage,
    SceneDefinition Scene,
    string ManuscriptUrl,
    string BackToWorldUrl);

public sealed record CourseLessonNavVm(
    int Order,
    string Slug,
    string PedagogicalTitle,
    bool IsCurrent,
    bool IsDone,
    bool IsUnlocked,
    string? Url);

public sealed record ManuscriptPageVm(
    KidsStatusBannerVm Status,
    int QuestId,
    string Slug,
    string CourseLabel,
    int PageNumber,
    string PedagogicalTitle,
    string Summary,
    string AnalogyTitle,
    string AnalogyText,
    IReadOnlyList<ManuscriptSection> Sections,
    CodePanelVm CodeExample,
    IReadOnlyList<CodeLineGuide> LineByLine,
    string ThinkPrompt,
    StickyNotePadVm NotePad,
    IReadOnlyList<AuthoredResource> Resources,
    IReadOnlyList<CourseLessonNavVm> CourseLessons,
    string PuzzleUrl,
    string SceneUrl,
    string SaveNoteUrl,
    string? ReviewNotice = null);

public sealed record QuestPuzzleVm(
    KidsStatusBannerVm Status,
    int QuestId,
    string Slug,
    string StoryTitle,
    string Title,
    string Prompt,
    IReadOnlyList<string> Options,
    IReadOnlyList<PuzzleQuestion> Questions,
    string CheckUrl,
    string ManuscriptUrl,
    string SpellUrl);

public sealed record SpellTestRowVm(string Name, bool Passed, bool Hidden, string Message);

public sealed record QuestSpellVm(
    KidsStatusBannerVm Status,
    int QuestId,
    string Slug,
    string StoryTitle,
    string SceneKind,
    string MascotKey,
    string MascotPrompt,
    string CodeBeforeBlank,
    string CodeAfterBlank,
    string BlankPlaceholder,
    string? CurrentChoice,
    IReadOnlyList<string> Choices,
    string? CodeTemplate,
    IReadOnlyList<SpellBlankSlot> Blanks,
    IReadOnlyList<string?> CurrentBlankChoices,
    int StarsEarned,
    bool Passed,
    bool UsedHint,
    int Mistakes,
    bool RiddleSolved,
    int LitLanternCount,
    string? FeedbackTitle,
    IReadOnlyList<SpellTestRowVm> Tests,
    HintLadder Hints,
    string? ActiveHintTier,
    string? ActiveHintText,
    MasterRiddle Riddle,
    string? RiddleFeedback,
    bool RiddleCorrect,
    ToolboxCardDefinition ToolboxCard,
    string? NextQuestUrl,
    string? NextQuestTitle,
    bool TrainingUnlockedNow,
    string ManuscriptUrl,
    string RunUrl,
    string HintUrl,
    string RiddleUrl,
    bool JustChecked = false,
    bool IsRetaking = false,
    bool RedirectToManuscriptForReview = false,
    string DoorDisplayText = "",
    string? RetakeUrl = null,
    string? PuzzleUrl = null);

public sealed record KidNoteSummaryVm(
    int QuestId,
    string LessonTitle,
    string Text,
    string ManuscriptUrl);

public sealed record KidManuscriptSummaryVm(
    int QuestId,
    string CourseLabel,
    int PageNumber,
    string LessonTitle,
    string StoryTitle,
    string Summary,
    bool IsCompleted,
    string ManuscriptUrl);

public sealed record BackpackVm(
    KidsStatusBannerVm Status,
    IReadOnlyList<KidManuscriptSummaryVm> Manuscripts,
    IReadOnlyList<ToolboxCardDefinition> UnlockedCards,
    int TotalCardsCount,
    IReadOnlyList<KidNoteSummaryVm> Notes,
    IReadOnlyList<CompanionCardVm> Party);

public sealed record VillageVm(
    KidsStatusBannerVm Status,
    IReadOnlyList<VillageLessonDefinition> Lessons);

public sealed record TrainingLetterVm(
    string Slug,
    int Order,
    string LetterFrom,
    string LetterTitle,
    string LetterBody,
    string ProblemTitle,
    string ProblemPrompt,
    string StarterCode,
    string SampleInput,
    string ExpectedOutput,
    string Hint,
    int HopeLightReward,
    bool IsSolved,
    IdeShellVm Ide);

public sealed record TrainingHallVm(
    KidsStatusBannerVm Status,
    bool IsUnlocked,
    IReadOnlyList<TrainingLetterVm> Letters,
    TrainingLetterVm? SelectedLetter,
    string RunUrl,
    string SubmitUrl);

public sealed record KidsCommunityVm(
    KidsStatusBannerVm Status,
    IReadOnlyList<CommunityPostVm> Posts,
    IReadOnlyList<string> Categories,
    string ActiveCategory,
    bool Posted,
    string AuthorName,
    string AuthorInitials);

public sealed record AskMentorVm(
    KidsStatusBannerVm Status,
    IReadOnlyList<QuestRowVm> RecentQuests,
    IReadOnlyList<KidMentorQuestion> Questions,
    bool MentorPosted,
    string? QuestionText);

public sealed record CourseTrialItemResultVm(
    string ItemId,
    int EarnedPoints,
    int MaxPoints,
    bool Passed,
    string Feedback,
    string? CorrectAnswerText = null);

public sealed record CourseTrialPageVm(
    KidsStatusBannerVm Status,
    int PlaceId,
    string PlaceSlug,
    string CourseTitle,
    string TrialTitle,
    string FormatBadge,
    string Description,
    int PassingPercentage,
    CourseTrialVariant ActiveVariant,
    int Attempts,
    int BestScore,
    int TotalPoints,
    bool AlreadyPassed,
    bool JustSubmitted,
    bool SubmittedPassed,
    int LastScore,
    int LastPercentage,
    IReadOnlyList<CourseTrialItemResultVm> ItemResults,
    IReadOnlyDictionary<string, string> SubmittedQuizAnswers,
    IReadOnlyDictionary<string, string[]> SubmittedBlankAnswers,
    IReadOnlyDictionary<string, string> SubmittedCodeAnswers,
    string SubmitUrl,
    string RetakeUrl,
    string? TransitionStoryUrl,
    string BackToWorldUrl);

public sealed record CourseTransitionStoryVm(
    KidsStatusBannerVm Status,
    string PlaceSlug,
    string CourseTitle,
    CourseTransitionStory Story,
    bool JustUnlocked,
    int? LastScore,
    int? LastTotalPoints,
    string BackToWorldUrl);

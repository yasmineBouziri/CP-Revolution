namespace CpHub.Modules.KidsAdventure.Domain;

public enum PlaceKind
{
    Course = 0,
    Village = 1,
    ComingSoon = 2
}

public enum QuestStep
{
    Scene = 0,
    Manuscript = 1,
    Puzzle = 2,
    Spell = 3
}

public sealed record IntroBeat(
    string Title,
    string Caption,
    string MascotKey,
    string Entrance,
    string PropKey,
    string SceneMood = "medina",
    string? SecondaryPropKey = null);

public sealed record WorldPlace(
    int Id,
    int Order,
    string Slug,
    string Title,
    string Subtitle,
    PlaceKind Kind,
    string CompanionMascot,
    int? RequiredQuestId,
    int? RequiredTrialPlaceId = null);

public sealed record CompanionBio(
    string Key,
    string Name,
    string Role,
    string JoinNote,
    int? UnlockedAfterQuestId);

public sealed record SceneBeat(
    string SpeakerName,
    string MascotKey,
    string Position,
    string Entrance,
    string Dialogue,
    string? PropKey = null);

public sealed record SceneDefinition(
    string BackdropKey,
    string MoodLabel,
    IReadOnlyList<SceneBeat> Beats);

public sealed record AuthoredResource(
    string Title,
    string Kind,
    string Url,
    string? Description = null,
    string? Source = null);

public sealed record CodeLineGuide(
    string Code,
    string Meaning);

public sealed record ManuscriptSection(
    string Heading,
    string Body,
    string? DiagramAsset = null,
    string? DiagramAlt = null,
    string? DiagramCaption = null,
    string? CodeLanguage = null,
    string? CodeSnippet = null,
    string? ScreenOutput = null,
    string? CalloutTitle = null,
    string? CalloutText = null);

public sealed record ManuscriptDefinition(
    int PageNumber,
    string PedagogicalTitle,
    string Summary,
    string AnalogyTitle,
    string AnalogyText,
    string CodeLanguage,
    string CodeExample,
    string ThinkPrompt,
    IReadOnlyList<AuthoredResource> Resources,
    IReadOnlyList<CodeLineGuide>? LineByLine = null,
    IReadOnlyList<ManuscriptSection>? Sections = null);

public sealed record PuzzleQuestion(
    string Prompt,
    IReadOnlyList<string> Options,
    int CorrectOptionIndex,
    string SuccessMessage,
    string RetryHint);

public sealed record PuzzleDefinition(
    string Title,
    string Prompt,
    IReadOnlyList<string> Options,
    int CorrectOptionIndex,
    string SuccessMessage,
    string RetryHint,
    IReadOnlyList<PuzzleQuestion>? Questions = null);

public sealed record SpellTestCase(
    string Name,
    string Input,
    string ExpectedOutput,
    bool Hidden);

public sealed record HintLadder(
    string Nudge,
    string Clue,
    string Almost);

public sealed record MasterRiddle(
    string Prompt,
    IReadOnlyList<string> Options,
    int CorrectIndex,
    string Explanation);

public sealed record SpellBlankSlot(
    string Placeholder,
    string Label,
    IReadOnlyList<string> Choices,
    string ExpectedValue);

public sealed record SpellDefinition(
    string SceneKind,
    string MascotKey,
    string MascotPrompt,
    string CodeBeforeBlank,
    string CodeAfterBlank,
    string BlankPlaceholder,
    IReadOnlyList<string> Choices,
    string ExpectedValue,
    string FullCodeTemplate,
    IReadOnlyList<SpellTestCase> Tests,
    HintLadder Hints,
    MasterRiddle Riddle,
    string SuccessHeadline,
    string FailHeadline,
    string? CodeTemplate = null,
    IReadOnlyList<SpellBlankSlot>? Blanks = null);

public sealed record ToolboxCardDefinition(
    string Id,
    int QuestId,
    string Title,
    string ConceptTag,
    string Summary,
    string SyntaxSnippet,
    string Tip);

public sealed record QuestDefinition(
    int Id,
    int Order,
    int PlaceId,
    string Slug,
    string StoryTitle,
    string ManuscriptTitle,
    int ManuscriptPage,
    bool IsBoss,
    string? CompanionJoinedKey,
    SceneDefinition IntroScene,
    ManuscriptDefinition Manuscript,
    PuzzleDefinition Puzzle,
    SpellDefinition Spell,
    ToolboxCardDefinition ToolboxCard);

public sealed record VillageLessonDefinition(
    string Slug,
    string Title,
    string Subtitle,
    string ConceptBadge,
    string StoryIntro,
    IReadOnlyList<string> Steps,
    string ThinkPrompt,
    string ThinkAnswer);

public sealed record TrainingProblemDefinition(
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
    int HopeLightReward);

public enum CourseTrialItemKind
{
    Quiz = 0,
    CodeBlanks = 1,
    CodeProblem = 2
}

public sealed record CourseTrialItem(
    string Id,
    CourseTrialItemKind Kind,
    string Prompt,
    string? CodeSnippet = null,
    IReadOnlyList<string>? Options = null,
    int CorrectOptionIndex = 0,
    string? Explanation = null,
    string? CodeTemplate = null,
    IReadOnlyList<SpellBlankSlot>? Blanks = null,
    string? StarterCode = null,
    string? SampleInput = null,
    string? ExpectedOutput = null,
    string? Hint = null,
    int Points = 1);

public sealed record CourseTrialVariant(
    string Id,
    string Title,
    string Subtitle,
    IReadOnlyList<CourseTrialItem> Items);

public sealed record CourseTransitionBeat(
    string SpeakerName,
    string MascotKey,
    string Entrance,
    string Dialogue,
    string Position = "left");

public sealed record CourseTransitionStory(
    string Title,
    string BackdropAsset,
    string NextCtaLabel,
    string NextUrl,
    IReadOnlyList<CourseTransitionBeat> Beats);

public sealed record CourseTrialDefinition(
    int PlaceId,
    string PlaceSlug,
    string CourseTitle,
    string TrialTitle,
    string FormatBadge,
    string Description,
    int PassingPercentage,
    int HopeLightReward,
    IReadOnlyList<CourseTrialVariant> Variants,
    CourseTransitionStory TransitionStory);

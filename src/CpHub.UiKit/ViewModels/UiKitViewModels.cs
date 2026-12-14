using CpHub.Contracts;

namespace CpHub.UiKit.ViewModels;

public sealed record LevelBadgeVm(LevelKey Level, int Stage, string? Text = null)
{
    public string LevelModifier => Level switch
    {
        LevelKey.Beginner => "level--beginner",
        LevelKey.Intermediate => "level--intermediate",
        LevelKey.Advanced => "level--advanced",
        LevelKey.Expert => "level--expert",
        _ => "level--beginner"
    };

    public string DisplayText => Text ?? $"{Level} {Stage}";
}

public sealed record LevelAvatarVm(string Initials, LevelKey? Level, int Stage = 1, string Size = "md")
{
    public string LevelModifier => Level switch
    {
        LevelKey.Beginner => "level--beginner",
        LevelKey.Intermediate => "level--intermediate",
        LevelKey.Advanced => "level--advanced",
        LevelKey.Expert => "level--expert",
        _ => "level--beginner"
    };
}

public sealed record StreakChipVm(int Days);
public sealed record XpChipVm(int Xp);
public sealed record BellVm(int UnreadCount);

public sealed record VerdictTagVm(Verdict Verdict, string? Text = null);

public sealed record CodePanelVm(string Language, string Code, bool ShowLineNumbers = true);
public sealed record NoteVm(string Title, string Body);
public sealed record CheckQuestionVm(string Prompt, IReadOnlyList<string> Options, int? SelectedIndex = null);

public sealed record ProgressBarVm(int Percent, string? Label = null);
public sealed record StatTileVm(string Label, string Value, string Tone = "default");
public sealed record TagChipVm(string Text, string Tone = "default");
public sealed record ButtonVm(string Text, string Variant = "brand", string? Href = null);

public enum StickerUiState { Done, WeakSpot, InProgress, ReviewOnly, Locked }

public sealed record TopicStickerVm(
    string Title,
    StickerUiState State,
    string Subtitle,
    int? ProgressPercent = null,
    string? Url = null);

/// <summary>
/// Modern Split C++17 IDE shell (live syntax overlay + tabbed bottom console + Zen toggle).
/// </summary>
public sealed record IdeShellVm(
    string Language,
    string InitialCode,
    string CustomInput,
    string? RunActionUrl = null,
    string? SubmitActionUrl = null,
    bool DemoMode = false);

/// <summary>
/// Resource item that opens in the Slide-Over File Preview Drawer.
/// </summary>
public sealed record ResourceCardVm(
    string Title,
    string Kind, // pdf | image | link
    string Url,
    string Author,
    string Topic,
    bool IsApproved = true,
    string? Description = null);

/// <summary>
/// Sticky-paper Margin Note pad for lessons &amp; notebook.
/// </summary>
public sealed record StickyNotePadVm(
    string LessonTitle,
    string Text,
    string StatusText = "Saved");

/// <summary>
/// Structured Card-Row replacing rigid HTML tables.
/// </summary>
public sealed record CardRowVm(
    string Title,
    string Subtitle,
    string Url,
    string Topic,
    LevelKey Level,
    int Stage,
    string MetaText,
    Verdict? Verdict = null,
    string? StatusLabel = null,
    string? ActionText = null);

/// <summary>
/// Split Calendar Workbench (Month grid left + Day Agenda right).
/// </summary>
public sealed record CalendarDayVm(
    int Day,
    bool InMonth,
    bool IsToday,
    bool IsSelected,
    bool HasOnline,
    bool HasOnsite,
    bool IsGoing,
    string IsoDate);

public sealed record CalendarEventCardVm(
    string DateIso,
    string Time,
    string Title,
    string Source,
    string? Place,
    EventMode Mode,
    bool IsRegistered,
    string? ReminderText = null);

public sealed record CalendarWorkbenchVm(
    string MonthTitle,
    IReadOnlyList<CalendarDayVm> Days,
    IReadOnlyList<CalendarEventCardVm> Events,
    string SelectedDateIso);

public sealed record EmptyStateVm(
    string Title,
    string Description,
    string? ActionText = null,
    string? ActionUrl = null);

public sealed record ToastVm(
    string Title,
    string Message,
    string Tone = "success"); // success | info | danger

/// <summary>
/// Community composer bar (spec Board 6).
/// </summary>
public sealed record CommunityComposerVm(
    string AuthorInitials,
    string AuthorName,
    LevelKey AuthorLevel,
    int AuthorStage);

/// <summary>
/// Community post card with pinned mentor answer and nested comments (spec Board 6 &amp; section 4.7).
/// </summary>
public sealed record PostCommentVm(
    string AuthorName,
    string AuthorInitials,
    LevelKey AuthorLevel,
    int AuthorStage,
    string Age,
    string Text,
    bool IsMentor = false);

public sealed record PostAnswerVm(
    string AuthorName,
    LevelKey AuthorLevel,
    int AuthorStage,
    string Body,
    int HelpfulCount,
    bool IsMentor = true);

public sealed record CommunityPostVm(
    string AuthorName,
    string AuthorInitials,
    LevelKey AuthorLevel,
    int AuthorStage,
    string Category,
    string Age,
    string Title,
    string Body,
    IReadOnlyList<string> Tags,
    CodePanelVm? Code = null,
    PostAnswerVm? PinnedAnswer = null,
    IReadOnlyList<PostCommentVm>? Comments = null,
    int HelpfulCount = 0,
    int AnswersCount = 0,
    string? LessonTitle = null,
    string? LessonUrl = null,
    bool KidsVisible = false,
    bool IsClub = false,
    bool CanAddToCalendar = false);

public sealed record NavItemVm(string Key, string Label, string Url, bool IsActive);

public sealed record ProfileMenuVm(
    string DisplayName,
    string Initials,
    string University,
    LevelKey? Level,
    int Stage,
    int StageProgressPercent);

public sealed record NavBarVm(
    IReadOnlyList<NavItemVm> Items,
    string SearchQuery,
    StreakChipVm Streak,
    XpChipVm Xp,
    BellVm Bell,
    ProfileMenuVm Profile);

public sealed record KidsNavBarVm(
    IReadOnlyList<NavItemVm> Items,
    int Stars,
    int Lives,
    string Initials);

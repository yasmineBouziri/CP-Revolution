using CpHub.Contracts;

namespace CpHub.Modules.Community.Web.ViewModels;

/// <summary>Screen contract of /community (spec 4.7, plus paging and search).</summary>
public sealed record FeedPageVm(ComposerVm Composer, FeedMenuVm Menu, IReadOnlyList<PostCardVm> Posts, string? Query,
    string Heading, string? NextPageUrl, string? Message);

/// <summary>The composer bar. Kinds: question, problem, tip go to /community/compose; resource goes to /resources/upload.</summary>
public sealed record ComposerVm(bool CanPost, string Name, string Initials, LevelKey? Level, int Stage);

public sealed record FeedMenuVm(IReadOnlyList<FeedMenuItemVm> Items);

public sealed record FeedMenuItemVm(string Key, string Label, string Url, bool Active);

public sealed record PostCardVm(
    string Id, string Url, AuthorVm Author, PostKind Kind, string Category, string Age, string Title, string BodyHtml, CodeVm? Code,
    AnswerVm? Pinned, int Helpful, int Answers, LessonLinkVm? Lesson, bool KidsVisible,
    IReadOnlyList<string> Tags, ProblemLinkVm? Problem, bool HelpfulByMe, bool SavedByMe, bool CanVote);

/// <summary>Author line; the theme colours it with the level (LevelStyle).</summary>
public sealed record AuthorVm(int UserId, string Name, string Initials, LevelKey? Level, int Stage, bool IsMentor);

public sealed record CodeVm(string Language, string Text);

public sealed record AnswerVm(string Id, AuthorVm Author, string BodyHtml, CodeVm? Code, int Helpful, bool Accepted, string Age,
    bool HelpfulByMe, bool CanVote, bool CanAccept, IReadOnlyList<CommentVm> Comments);

public sealed record CommentVm(AuthorVm Author, string Text, string Age);

public sealed record LessonLinkVm(int LessonId, string Url, string Title);

public sealed record ProblemLinkVm(string Url, string Platform);

/// <summary>Screen contract of /community/post/{id}.</summary>
public sealed record PostPageVm(PostCardVm Post, IReadOnlyList<AnswerVm> Answers, IReadOnlyList<CommentVm> Comments,
    bool CanAnswer, bool CanToggleKids, bool CanModerate, bool CanReport, string? Message, bool IsError);

/// <summary>Screen contract of /community/compose.</summary>
public sealed record ComposeVm(PostKind Kind, string Title, string Body, string? Code, string Category, string Tags, string? ProblemUrl,
    int? LessonId, bool KidsVisible, IReadOnlyList<string> Categories, IReadOnlyList<string> Errors, string? DuplicateUrl);

/// <summary>Screen contract of /mentor/queue.</summary>
public sealed record MentorQueueVm(IReadOnlyList<KidQuestionVm> Questions, IReadOnlyList<ReportVm> Reports, bool ShowAnswered);

public sealed record KidQuestionVm(string Id, string KidName, string Text, string? Context, string Age, IReadOnlyList<MentorReplyVm> Replies);

public sealed record MentorReplyVm(string MentorName, string Text, string Age);

public sealed record ReportVm(string Id, string PostTitle, string Target, string Reason, string Age, string Url);

/// <summary>Screen contract of /community/kids-corner: read-only kids-visible posts and the kid's own questions.</summary>
public sealed record KidsCornerVm(IReadOnlyList<PostCardVm> Posts, IReadOnlyList<KidQuestionVm> MyQuestions, bool CanAsk, bool JustAsked);

/// <summary>Widget Trending (community.side).</summary>
public sealed record TrendingVm(IReadOnlyList<TrendingTagVm> Tags);

public sealed record TrendingTagVm(string Tag, int Count, string Url);

/// <summary>Widget AskQuestion (lesson.margin): a compose link tagged to the lesson.</summary>
public sealed record AskQuestionVm(int? LessonId, string Url);

using CpHub.Contracts;
using CpHub.Modules.Community.Application;
using CpHub.Modules.Community.Domain;
using CpHub.Modules.Community.Infrastructure;
using CpHub.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CpHub.Modules.Community.Tests;

internal sealed class FixedClock : IClock
{
    public DateTime UtcNow { get; set; } = new(2026, 12, 22, 10, 0, 0, DateTimeKind.Utc);
    public DateOnly TunisToday => DateOnly.FromDateTime(UtcNow.AddHours(1));
}

internal sealed class RecordingBus : IEventBus
{
    public List<object> Events { get; } = [];
    public Task PublishAsync<T>(T e, CancellationToken ct = default) where T : IDomainEvent { Events.Add(e!); return Task.CompletedTask; }
}

internal sealed class RecordingNotebook : INotebookService
{
    public List<(int User, SavedItem Item)> Saved { get; } = [];
    public Task SaveAsync(int userId, SavedItem item, CancellationToken ct = default) { Saved.Add((userId, item)); return Task.CompletedTask; }
    public Task<IReadOnlyList<NoteInfo>> NotesForLessonAsync(int userId, int lessonId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<NoteInfo>>([]);
}

internal sealed class RecordingNotifications : INotificationService
{
    public List<NotificationRequest> Sent { get; } = [];
    public Task SendAsync(NotificationRequest r, CancellationToken ct = default) { Sent.Add(r); return Task.CompletedTask; }
}

public abstract class CommunityTestBase
{
    internal readonly FixedClock Clock = new();
    internal readonly InMemoryCommunityStore Store = new();
    internal readonly RecordingBus Bus = new();
    internal readonly RecordingNotebook Notebook = new();
    internal readonly RecordingNotifications Notifications = new();
    internal readonly IServiceProvider Services;
    internal readonly IOptions<CommunityOptions> Options = Microsoft.Extensions.Options.Options.Create(new CommunityOptions { PageSize = 2 });

    internal static readonly Viewer Asker = new(2, false, false);
    internal static readonly Viewer Helper = new(3, false, false);
    internal static readonly Viewer Mentor = new(7, true, false);
    internal static readonly Viewer Kid = new(20, false, true);

    protected CommunityTestBase()
    {
        Services = new ServiceCollection()
            .AddSingleton<INotebookService>(Notebook)
            .AddSingleton<INotificationService>(Notifications)
            .BuildServiceProvider();
    }

    internal CreatePostHandler Create => new(Store, Clock, Options, Services);
    internal PostActions Actions => new(Store, Clock, Bus, Services);

    internal async Task<string> QuestionAsync(Viewer by, string title = "How do I use a segment tree?", bool kids = false)
    {
        var r = await Create.HandleAsync(new CreatePostCommand(by, PostKind.Question, title, "Body text", null, null, Categories.HelpWithProblem, "dp, Graphs", null, null, kids));
        Assert.True(r.Succeeded, string.Join(",", r.Errors));
        return r.PostId!;
    }
}

public class ComposeTests : CommunityTestBase
{
    [Fact]
    public async Task Same_codeforces_problem_is_shared_only_once()
    {
        var first = await Create.HandleAsync(new CreatePostCommand(Asker, PostKind.Problem, "Nice greedy", "", null, null, Categories.HelpWithProblem,
            "", "https://codeforces.com/problemset/problem/1900/A", null, false));
        var again = await Create.HandleAsync(new CreatePostCommand(Helper, PostKind.Problem, "Same one", "", null, null, Categories.HelpWithProblem,
            "", "https://www.codeforces.com/contest/1900/problem/a/", null, false));

        Assert.True(first.Succeeded);
        Assert.False(again.Succeeded);
        Assert.Equal(first.PostId, again.DuplicateOf);
    }

    [Theory]
    [InlineData("https://codeforces.com/problemset/problem/1900/A", "codeforces.com/problem/1900/A")]
    [InlineData("https://m1.codeforces.com/contest/1900/problem/A", "codeforces.com/problem/1900/A")]
    [InlineData("https://cses.fi/problemset/task/1068/", "cses.fi/problemset/task/1068")]
    public void Problem_urls_are_normalised(string url, string key) => Assert.Equal(key, ProblemUrl.Parse(url)!.UrlKey);

    [Fact]
    public void Non_http_links_are_refused() => Assert.Null(ProblemUrl.Parse("javascript:alert(1)"));

    [Fact]
    public async Task Invalid_posts_list_every_reason_and_kids_cannot_post()
    {
        var bad = await Create.HandleAsync(new CreatePostCommand(Asker, PostKind.Question, "Hi", "", null, null, "Nope", null, null, null, false));
        Assert.Equal(3, bad.Errors.Count); // title, body, category

        var kid = await Create.HandleAsync(new CreatePostCommand(Kid, PostKind.Question, "A real title", "body", null, null, Categories.LearningPath, null, null, null, false));
        Assert.False(kid.Succeeded);
    }

    [Fact]
    public async Task Tags_are_cleaned()
    {
        var id = await QuestionAsync(Asker);
        Assert.Equal(["dp", "graphs"], (await Store.GetPostAsync(id))!.Tags);
    }

    [Fact]
    public void Post_text_is_encoded_before_formatting()
    {
        var html = SafeText.ToHtml("<script>x</script> use `a<b` and **this**\n\nnext");
        Assert.DoesNotContain("<script>", html);
        Assert.Contains("<code>a&lt;b</code>", html);
        Assert.Contains("<strong>this</strong>", html);
        Assert.Equal(2, html.Split("<p>").Length - 1);
    }
}

public class PostActionTests : CommunityTestBase
{
    [Fact]
    public async Task No_voting_on_own_post_and_votes_toggle()
    {
        var id = await QuestionAsync(Asker);

        Assert.Equal(CommunityErrors.OwnContent, (await Actions.ToggleHelpfulAsync(Asker, id, null)).Error);
        Assert.True((await Actions.ToggleHelpfulAsync(Helper, id, null)).Value);
        Assert.False((await Actions.ToggleHelpfulAsync(Helper, id, null)).Value);
        Assert.Empty((await Store.GetPostAsync(id))!.HelpfulVoters);
    }

    [Fact]
    public async Task Answering_publishes_AnswerPosted_except_on_your_own_post()
    {
        var id = await QuestionAsync(Asker);
        await Actions.AnswerAsync(Helper, id, "Use lazy propagation.", null, null);
        await Actions.AnswerAsync(Asker, id, "Thanks, adding details.", null, null);

        var e = Assert.Single(Bus.Events.OfType<AnswerPosted>());
        Assert.Equal((2, 3, id), (e.PostAuthorId, e.AnswerAuthorId, e.PostId));
    }

    [Fact]
    public async Task Only_asker_or_mentor_accepts_and_the_answer_is_pinned()
    {
        var id = await QuestionAsync(Asker);
        await Actions.AnswerAsync(Helper, id, "First answer", null, null);
        await Actions.AnswerAsync(Mentor, id, "Mentor answer", null, null);
        var post = (await Store.GetPostAsync(id))!;
        var helperAnswer = post.Answers[0].Id;
        var mentorAnswer = post.Answers[1].Id;

        Assert.Equal(CommunityErrors.NotAllowed, (await Actions.AcceptAsync(new Viewer(9, false, false), id, helperAnswer)).Error);
        Assert.True((await Actions.AcceptAsync(Asker, id, helperAnswer)).IsSuccess);
        Assert.True((await Actions.AcceptAsync(Asker, id, helperAnswer)).IsSuccess); // again: no second event
        Assert.True((await Actions.AcceptAsync(Mentor, id, mentorAnswer)).IsSuccess);

        Assert.Equal(mentorAnswer, post.PinnedAnswerId);
        Assert.Single(post.Answers, a => a.Accepted);
        Assert.Equal([3, 7], Bus.Events.OfType<AnswerAccepted>().Select(e => e.AnswerAuthorId));
    }

    [Fact]
    public async Task Saving_goes_to_the_notebook_once()
    {
        var id = await QuestionAsync(Asker);
        Assert.True((await Actions.ToggleSaveAsync(Helper, id)).Value);
        Assert.False((await Actions.ToggleSaveAsync(Helper, id)).Value);

        var saved = Assert.Single(Notebook.Saved);
        Assert.Equal((3, SavedItemKind.Post, $"/community/post/{id}"), (saved.User, saved.Item.Kind, saved.Item.Link));
    }

    [Fact]
    public async Task Kids_flag_is_set_by_author_or_mentor_only()
    {
        var id = await QuestionAsync(Asker);
        Assert.True((await Actions.SetKidsVisibleAsync(Helper, id, true)).IsFailure);
        Assert.True((await Actions.SetKidsVisibleAsync(Mentor, id, true)).IsSuccess);
        Assert.True((await Store.GetPostAsync(id))!.KidsVisible);
    }

    [Fact]
    public async Task Approved_report_removes_the_answer_and_unpins_it()
    {
        var id = await QuestionAsync(Asker);
        await Actions.AnswerAsync(Helper, id, "Spam answer", null, null);
        var answerId = (await Store.GetPostAsync(id))!.Answers[0].Id;
        await Actions.AcceptAsync(Asker, id, answerId);
        await Actions.ReportAsync(Mentor, id, answerId, "spam link");
        await Actions.ReportAsync(new Viewer(9, false, false), id, answerId, "spam");

        var moderation = new ReportsModerationSource(Store);
        var pending = await moderation.GetPendingAsync();
        Assert.Equal(2, pending.Count);
        await moderation.ResolveAsync(pending[0].Id, new ModerationDecision(true, null));

        var post = (await Store.GetPostAsync(id))!;
        Assert.Null(post.PinnedAnswerId);
        Assert.Empty(post.VisibleAnswers);
        Assert.Empty(await moderation.GetPendingAsync()); // both reports on the same answer settled
    }
}

public class FeedAndKidsTests : CommunityTestBase
{
    private FeedHandler Feed => new(Store, new AuthorLookup(Services), Clock, Options);

    [Fact]
    public async Task Feed_pages_filters_and_searches()
    {
        await QuestionAsync(Asker, "Segment tree lazy question");
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
        await QuestionAsync(Asker, "Dijkstra with negative edges");
        Clock.UtcNow = Clock.UtcNow.AddMinutes(1);
        await QuestionAsync(Asker, "Binary search on answer");

        var first = await Feed.HandleAsync(new FeedQuery(Helper, null, false, null, null, 1));
        Assert.Equal(["Binary search on answer", "Dijkstra with negative edges"], first.Posts.Select(p => p.Title));
        Assert.NotNull(first.NextPageUrl);

        var search = await Feed.HandleAsync(new FeedQuery(Helper, null, false, "dijkstra", null, 1));
        Assert.Equal("Dijkstra with negative edges", Assert.Single(search.Posts).Title);

        var other = await Feed.HandleAsync(new FeedQuery(Helper, "contests", false, null, null, 1));
        Assert.Empty(other.Posts);
    }

    [Fact]
    public async Task Kids_only_see_kids_visible_posts_and_read_only()
    {
        var hidden = await QuestionAsync(Asker, "Member only question");
        var visible = await QuestionAsync(Mentor, "What is a loop?", kids: true);

        var corner = await new KidsCornerHandler(Store, new AuthorLookup(Services), Clock).HandleAsync(20, false);
        var card = Assert.Single(corner.Posts);
        Assert.Equal(visible, card.Id);
        Assert.False(card.CanVote);

        var page = new PostPageHandler(Store, new AuthorLookup(Services), Clock);
        Assert.True((await page.HandleAsync(new PostPageQuery(Kid, hidden, false))).IsFailure);
        Assert.True((await page.HandleAsync(new PostPageQuery(Kid, visible, false))).IsSuccess);
    }

    [Fact]
    public async Task Kid_questions_reach_mentors_and_replies_notify_the_kid()
    {
        var actions = new KidQuestionActions(Store, Clock, Services);
        Assert.True((await actions.AskAsync(20, "Why does my robot stop?", "Quest 1")).IsSuccess);

        var queue = new MentorQueueHandler(Store, new AuthorLookup(Services), Clock);
        var q = Assert.Single((await queue.HandleAsync(false)).Questions);
        Assert.True((await actions.ReplyAsync(7, q.Id, "Your loop ends after one step: check the condition.")).IsSuccess);

        Assert.Empty((await queue.HandleAsync(false)).Questions);
        Assert.Equal(20, Assert.Single(Notifications.Sent).UserId);
    }

    [Fact]
    public async Task Trending_counts_recent_tags()
    {
        await QuestionAsync(Asker, "First dp question");
        await QuestionAsync(Asker, "Second dp question");
        var trending = await new TrendingHandler(Store, Clock, Options).HandleAsync();
        Assert.Equal(("dp", 2), (trending.Tags[0].Tag, trending.Tags[0].Count));
    }

    [Fact]
    public async Task Seed_data_loads()
    {
        var store = new InMemoryCommunityStore();
        SeedData.Fill(store, Clock.UtcNow);
        Assert.NotNull((await store.GetPostAsync("seed-dp-1"))!.Pinned);
    }
}

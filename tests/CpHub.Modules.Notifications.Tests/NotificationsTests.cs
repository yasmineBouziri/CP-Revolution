using CpHub.Contracts;
using CpHub.Infrastructure.Shared.Email;
using CpHub.Modules.Notifications.Application;
using CpHub.Modules.Notifications.Domain;
using CpHub.Modules.Notifications.Infrastructure;
using CpHub.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CpHub.Modules.Notifications.Tests;

internal sealed class FixedClock(DateTime utcNow) : IClock
{
    public DateTime UtcNow { get; set; } = utcNow;
    public DateOnly TunisToday => DateOnly.FromDateTime(UtcNow.AddHours(1));
}

internal sealed class RecordingEmailSender : IEmailSender
{
    public List<EmailMessage> Sent { get; } = [];
    public Task SendAsync(EmailMessage message, CancellationToken ct = default) { Sent.Add(message); return Task.CompletedTask; }
}

internal sealed class FakeDirectory(params UserSummary[] users) : IUserDirectory
{
    public Task<UserSummary?> GetAsync(int userId, CancellationToken ct = default) => Task.FromResult(users.FirstOrDefault(u => u.Id == userId));
    public Task<IReadOnlyList<UserSummary>> GetManyAsync(IEnumerable<int> ids, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<UserSummary>>(users.Where(u => ids.Contains(u.Id)).ToList());
}

public class NotificationServiceTests
{
    private readonly FixedClock _clock = new(new DateTime(2026, 12, 22, 10, 0, 0, DateTimeKind.Utc));
    private readonly IOptions<NotificationsOptions> _options = Options.Create(new NotificationsOptions { DevEmailOverride = "inbox@test.local" });
    private readonly InMemoryNotificationSettingsStore _settings = new();
    private readonly RecordingEmailSender _email = new();
    private readonly InMemoryNotificationStore _store;

    public NotificationServiceTests() => _store = new InMemoryNotificationStore(_clock, _options);

    private NotificationService Create(params UserSummary[] users)
    {
        var sp = new ServiceCollection().AddSingleton<IUserDirectory>(new FakeDirectory(users)).BuildServiceProvider();
        return new NotificationService(_store, _settings, new ConfiguredRecipientAddressResolver(_options), _email, _clock, sp,
            NullLogger<NotificationService>.Instance);
    }

    private static UserSummary Member(int id) => new(id, "Sarra", "SA", LevelKey.Intermediate, 2, Roles.Member);
    private static UserSummary Kid(int id) => new(id, "Kid", "KD", null, 1, Roles.Kid);

    [Fact]
    public async Task Default_settings_put_it_in_the_bell_and_email_reminders()
    {
        await Create(Member(1)).SendAsync(new NotificationRequest(1, "reminder", "Round starts in 1 hour", "Codeforces Round", "/calendar"));

        Assert.Equal(1, await _store.UnreadCountAsync(1));
        Assert.Single(_email.Sent);
        Assert.Equal("inbox@test.local", _email.Sent[0].To);
    }

    [Fact]
    public async Task Types_without_email_default_only_reach_the_bell()
    {
        await Create(Member(1)).SendAsync(new NotificationRequest(1, "answer-posted", "New answer", "..."));

        Assert.Equal(1, await _store.UnreadCountAsync(1));
        Assert.Empty(_email.Sent);
    }

    [Fact]
    public async Task Kids_never_get_email_except_parent_messages()
    {
        var service = Create(Kid(5));
        await service.SendAsync(new NotificationRequest(5, "reminder", "Reminder", "..."));
        Assert.Empty(_email.Sent);

        await service.SendAsync(new NotificationRequest(5, "parent", "Please confirm your child's account", "..."));
        Assert.Single(_email.Sent);
    }

    [Fact]
    public async Task User_settings_are_respected()
    {
        var service = Create(Member(1));
        var settings = new NotificationSettings { UserId = 1 };
        settings.ByType["reminder"] = new ChannelPreference(InApp: false, Email: false);
        await _settings.SaveAsync(settings);

        await service.SendAsync(new NotificationRequest(1, "reminder", "Reminder", "..."));

        Assert.Equal(0, await _store.UnreadCountAsync(1));
        Assert.Empty(_email.Sent);
    }

    [Theory]
    [InlineData("/community/post/1", "/community/post/1")]
    [InlineData("https://codeforces.com/contests/1", "https://codeforces.com/contests/1")]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("//evil.example", null)]
    [InlineData("", null)]
    public void Only_safe_links_are_kept(string link, string? expected) => Assert.Equal(expected, NotificationService.SafeLink(link));
}

public class NotificationFactoryTests
{
    [Fact]
    public void Answering_your_own_post_notifies_nobody()
        => Assert.Empty(NotificationFactory.From(new AnswerPosted(PostAuthorId: 3, AnswerAuthorId: 3, PostId: "p1")));

    [Fact]
    public void An_answer_notifies_the_post_author_with_a_link_to_the_post()
    {
        var n = Assert.Single(NotificationFactory.From(new AnswerPosted(3, 4, "p1")));
        Assert.Equal(3, n.UserId);
        Assert.Equal("/community/post/p1", n.Link);
    }

    [Fact]
    public void Rejection_carries_the_mentor_note()
        => Assert.Contains("too blurry", Assert.Single(NotificationFactory.From(new ResourceRejected(2, 9, "too blurry"))).Body);

    [Fact]
    public void Kids_get_the_kids_welcome()
        => Assert.Equal("/kids", Assert.Single(NotificationFactory.From(new UserRegistered(7, IsKid: true))).Link);
}

public class InboxTests
{
    private readonly FixedClock _clock = new(new DateTime(2026, 12, 22, 10, 0, 0, DateTimeKind.Utc));

    private static Notification N(int user, DateTime at) => new()
    {
        Id = Guid.NewGuid().ToString("N"), UserId = user, Type = "general", Title = "t", Body = "b", CreatedAtUtc = at
    };

    [Fact]
    public async Task Inbox_is_newest_first_and_mark_read_only_touches_the_owner()
    {
        var options = Options.Create(new NotificationsOptions());
        var store = new InMemoryNotificationStore(_clock, options);
        var older = N(1, _clock.UtcNow.AddHours(-2));
        var newer = N(1, _clock.UtcNow);
        await store.AddAsync(older);
        await store.AddAsync(newer);

        var page = await new GetInboxHandler(store, _clock, options).HandleAsync(new GetInboxQuery(1));
        Assert.Equal([newer.Id, older.Id], page.Items.Select(i => i.Id));
        Assert.Equal(2, page.UnreadCount);

        var mark = new MarkReadHandler(store);
        Assert.True((await mark.HandleAsync(new MarkReadCommand(2, newer.Id))).IsFailure); // another user's id
        Assert.True((await mark.HandleAsync(new MarkReadCommand(1, newer.Id))).IsSuccess);
        Assert.Equal(1, await store.UnreadCountAsync(1));
    }

    [Fact]
    public async Task Old_notifications_are_dropped_after_the_retention_period()
    {
        var store = new InMemoryNotificationStore(_clock, Options.Create(new NotificationsOptions { RetentionDays = 90 }));
        await store.AddAsync(N(1, _clock.UtcNow.AddDays(-91)));
        await store.AddAsync(N(1, _clock.UtcNow));

        Assert.Single(await store.ListAsync(1, 50));
    }

    [Fact]
    public async Task Saving_settings_ignores_unknown_types()
    {
        var store = new InMemoryNotificationSettingsStore();
        await new SaveSettingsHandler(store).HandleAsync(new SaveSettingsCommand(1, ["reminder", "hacked-type"], []));

        var settings = await store.GetAsync(1);
        Assert.False(settings.ByType.ContainsKey("hacked-type"));
        Assert.Equal(new ChannelPreference(true, false), settings.For("reminder"));
    }
}

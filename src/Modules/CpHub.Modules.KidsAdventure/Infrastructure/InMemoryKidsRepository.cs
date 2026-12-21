using System.Collections.Concurrent;
using CpHub.Modules.KidsAdventure.Application;
using CpHub.Modules.KidsAdventure.Domain;

namespace CpHub.Modules.KidsAdventure.Infrastructure;

/// <summary>
/// Thread-safe in-memory store for kid profiles, quest progress, and kid_notes.
/// </summary>
internal sealed class InMemoryKidsRepository : IKidsRepository
{
    private readonly ConcurrentDictionary<int, KidAdventureProfile> _profiles = new();
    private readonly ConcurrentDictionary<(int UserId, int QuestId), QuestProgressRecord> _progress = new();
    private readonly ConcurrentDictionary<(int UserId, int PlaceId), CourseTrialProgressRecord> _trials = new();
    private readonly ConcurrentDictionary<(int UserId, int QuestId), KidNote> _notes = new();
    private readonly List<KidMentorQuestion> _mentorQuestions = [];
    private readonly List<KidCommunityPostRecord> _communityPosts = [];
    private readonly Lock _listGate = new();
    private int _nextNoteId;
    private int _nextMentorQuestionId;
    private int _nextCommunityPostId;

    public Task<KidAdventureProfile> GetOrCreateProfileAsync(int userId, CancellationToken ct = default)
    {
        var profile = _profiles.GetOrAdd(userId, id =>
            new KidAdventureProfile(id, IntroSeen: false, Lives: KidAdventureProfile.MaxLives, HopeLight: 0, TrainingSolvedSlugs: Array.Empty<string>()));
        return Task.FromResult(profile);
    }

    public Task SaveProfileAsync(KidAdventureProfile profile, CancellationToken ct = default)
    {
        _profiles[profile.UserId] = profile;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<QuestProgressRecord>> GetProgressAsync(int userId, CancellationToken ct = default)
    {
        var list = _progress.Values
            .Where(p => p.UserId == userId)
            .OrderBy(p => p.QuestId)
            .ToList();
        return Task.FromResult<IReadOnlyList<QuestProgressRecord>>(list);
    }

    public Task<QuestProgressRecord?> GetQuestProgressAsync(int userId, int questId, CancellationToken ct = default)
    {
        _progress.TryGetValue((userId, questId), out var record);
        return Task.FromResult(record);
    }

    public Task UpsertQuestProgressAsync(QuestProgressRecord record, CancellationToken ct = default)
    {
        _progress.AddOrUpdate(
            (record.UserId, record.QuestId),
            record,
            (_, existing) => record with
            {
                Stars = Math.Max(existing.Stars, record.Stars),
                RiddleSolved = existing.RiddleSolved || record.RiddleSolved,
                ZeroLivesReviewed = existing.ZeroLivesReviewed || record.ZeroLivesReviewed
            });
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<CourseTrialProgressRecord>> GetTrialProgressAsync(int userId, CancellationToken ct = default)
    {
        var list = _trials.Values
            .Where(t => t.UserId == userId)
            .OrderBy(t => t.PlaceId)
            .ToList();
        return Task.FromResult<IReadOnlyList<CourseTrialProgressRecord>>(list);
    }

    public Task<CourseTrialProgressRecord?> GetCourseTrialProgressAsync(int userId, int placeId, CancellationToken ct = default)
    {
        _trials.TryGetValue((userId, placeId), out var record);
        return Task.FromResult(record);
    }

    public Task UpsertCourseTrialProgressAsync(CourseTrialProgressRecord record, CancellationToken ct = default)
    {
        _trials.AddOrUpdate(
            (record.UserId, record.PlaceId),
            record,
            (_, existing) => record with
            {
                Passed = existing.Passed || record.Passed,
                BestScore = Math.Max(existing.BestScore, record.BestScore)
            });
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<KidNote>> GetNotesAsync(int userId, CancellationToken ct = default)
    {
        var notes = _notes.Values
            .Where(n => n.UserId == userId)
            .OrderBy(n => n.QuestId)
            .ToList();
        return Task.FromResult<IReadOnlyList<KidNote>>(notes);
    }

    public Task<KidNote?> GetNoteAsync(int userId, int questId, CancellationToken ct = default)
    {
        _notes.TryGetValue((userId, questId), out var note);
        return Task.FromResult(note);
    }

    public Task<KidNote> UpsertNoteAsync(int userId, int questId, string text, DateTime utcNow, CancellationToken ct = default)
    {
        var trimmed = (text ?? string.Empty).Trim();
        var note = _notes.AddOrUpdate(
            (userId, questId),
            _ => new KidNote(Interlocked.Increment(ref _nextNoteId), userId, questId, trimmed, utcNow),
            (_, existing) => existing with { Text = trimmed, UpdatedAtUtc = utcNow });
        return Task.FromResult(note);
    }

    public Task<IReadOnlyList<KidMentorQuestion>> GetMentorQuestionsAsync(int userId, CancellationToken ct = default)
    {
        lock (_listGate)
        {
            IReadOnlyList<KidMentorQuestion> list = _mentorQuestions
                .Where(q => q.UserId == userId)
                .OrderByDescending(q => q.CreatedAtUtc)
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<KidMentorQuestion> AddMentorQuestionAsync(
        int userId, string? questSlug, string? questTitle, string questionText, DateTime utcNow, CancellationToken ct = default)
    {
        lock (_listGate)
        {
            var item = new KidMentorQuestion(
                ++_nextMentorQuestionId,
                userId,
                string.IsNullOrWhiteSpace(questSlug) ? null : questSlug.Trim(),
                string.IsNullOrWhiteSpace(questTitle) ? null : questTitle.Trim(),
                (questionText ?? string.Empty).Trim(),
                utcNow);
            _mentorQuestions.Add(item);
            return Task.FromResult(item);
        }
    }

    public Task<IReadOnlyList<KidCommunityPostRecord>> GetCommunityPostsAsync(CancellationToken ct = default)
    {
        lock (_listGate)
        {
            IReadOnlyList<KidCommunityPostRecord> list = _communityPosts
                .OrderByDescending(p => p.CreatedAtUtc)
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<KidCommunityPostRecord> AddCommunityPostAsync(
        int userId, string authorName, string authorInitials, string category, string title, string body, string? codeSnippet, DateTime utcNow, CancellationToken ct = default)
    {
        lock (_listGate)
        {
            var post = new KidCommunityPostRecord(
                ++_nextCommunityPostId,
                userId,
                authorName,
                authorInitials,
                category,
                title.Trim(),
                body.Trim(),
                string.IsNullOrWhiteSpace(codeSnippet) ? null : codeSnippet.Trim(),
                utcNow);
            _communityPosts.Add(post);
            return Task.FromResult(post);
        }
    }
}

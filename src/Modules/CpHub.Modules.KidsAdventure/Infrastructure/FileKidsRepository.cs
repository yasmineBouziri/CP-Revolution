using System.Text.Json;
using CpHub.Modules.KidsAdventure.Application;
using CpHub.Modules.KidsAdventure.Domain;

namespace CpHub.Modules.KidsAdventure.Infrastructure;

/// <summary>
/// File-backed JSON store for kid profiles, quest progress, and kid_notes across restarts
/// (until MySQL EF Core DbContext is wired with Directory.Packages.props approval).
/// </summary>
internal sealed class FileKidsRepository : IKidsRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private sealed class Snapshot
    {
        public int NextNoteId { get; set; }
        public int NextMentorQuestionId { get; set; }
        public int NextCommunityPostId { get; set; }
        public List<KidAdventureProfile> Profiles { get; set; } = [];
        public List<QuestProgressRecord> Progress { get; set; } = [];
        public List<CourseTrialProgressRecord> CourseTrials { get; set; } = [];
        public List<KidNote> Notes { get; set; } = [];
        public List<KidMentorQuestion> MentorQuestions { get; set; } = [];
        public List<KidCommunityPostRecord> CommunityPosts { get; set; } = [];
    }

    private readonly string _filePath;
    private readonly Lock _gate = new();

    public FileKidsRepository(string filePath)
    {
        _filePath = filePath;
    }

    public Task<KidAdventureProfile> GetOrCreateProfileAsync(int userId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var snap = LoadLocked();
            var existing = snap.Profiles.FirstOrDefault(p => p.UserId == userId);
            if (existing is not null)
                return Task.FromResult(existing);

            var created = new KidAdventureProfile(
                userId, IntroSeen: false, Lives: KidAdventureProfile.MaxLives, HopeLight: 0, TrainingSolvedSlugs: Array.Empty<string>());
            snap.Profiles.Add(created);
            SaveLocked(snap);
            return Task.FromResult(created);
        }
    }

    public Task SaveProfileAsync(KidAdventureProfile profile, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var snap = LoadLocked();
            snap.Profiles.RemoveAll(p => p.UserId == profile.UserId);
            snap.Profiles.Add(profile);
            SaveLocked(snap);
            return Task.CompletedTask;
        }
    }

    public Task<IReadOnlyList<QuestProgressRecord>> GetProgressAsync(int userId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var snap = LoadLocked();
            IReadOnlyList<QuestProgressRecord> list = snap.Progress
                .Where(p => p.UserId == userId)
                .OrderBy(p => p.QuestId)
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<QuestProgressRecord?> GetQuestProgressAsync(int userId, int questId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var snap = LoadLocked();
            return Task.FromResult(snap.Progress.FirstOrDefault(p => p.UserId == userId && p.QuestId == questId));
        }
    }

    public Task UpsertQuestProgressAsync(QuestProgressRecord record, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var snap = LoadLocked();
            var existing = snap.Progress.FirstOrDefault(p => p.UserId == record.UserId && p.QuestId == record.QuestId);
            var merged = existing is null
                ? record
                : record with
                {
                    Stars = Math.Max(existing.Stars, record.Stars),
                    RiddleSolved = existing.RiddleSolved || record.RiddleSolved,
                    ZeroLivesReviewed = existing.ZeroLivesReviewed || record.ZeroLivesReviewed
                };
            snap.Progress.RemoveAll(p => p.UserId == record.UserId && p.QuestId == record.QuestId);
            snap.Progress.Add(merged);
            SaveLocked(snap);
            return Task.CompletedTask;
        }
    }

    public Task<IReadOnlyList<CourseTrialProgressRecord>> GetTrialProgressAsync(int userId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var snap = LoadLocked();
            IReadOnlyList<CourseTrialProgressRecord> list = snap.CourseTrials
                .Where(t => t.UserId == userId)
                .OrderBy(t => t.PlaceId)
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<CourseTrialProgressRecord?> GetCourseTrialProgressAsync(int userId, int placeId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var snap = LoadLocked();
            return Task.FromResult(snap.CourseTrials.FirstOrDefault(t => t.UserId == userId && t.PlaceId == placeId));
        }
    }

    public Task UpsertCourseTrialProgressAsync(CourseTrialProgressRecord record, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var snap = LoadLocked();
            var existing = snap.CourseTrials.FirstOrDefault(t => t.UserId == record.UserId && t.PlaceId == record.PlaceId);
            var merged = existing is null
                ? record
                : record with
                {
                    Passed = existing.Passed || record.Passed,
                    BestScore = Math.Max(existing.BestScore, record.BestScore)
                };
            snap.CourseTrials.RemoveAll(t => t.UserId == record.UserId && t.PlaceId == record.PlaceId);
            snap.CourseTrials.Add(merged);
            SaveLocked(snap);
            return Task.CompletedTask;
        }
    }

    public Task<IReadOnlyList<KidNote>> GetNotesAsync(int userId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var snap = LoadLocked();
            IReadOnlyList<KidNote> notes = snap.Notes
                .Where(n => n.UserId == userId)
                .OrderBy(n => n.QuestId)
                .ToList();
            return Task.FromResult(notes);
        }
    }

    public Task<KidNote?> GetNoteAsync(int userId, int questId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var snap = LoadLocked();
            return Task.FromResult(snap.Notes.FirstOrDefault(n => n.UserId == userId && n.QuestId == questId));
        }
    }

    public Task<KidNote> UpsertNoteAsync(int userId, int questId, string text, DateTime utcNow, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var snap = LoadLocked();
            var trimmed = (text ?? string.Empty).Trim();
            var existing = snap.Notes.FirstOrDefault(n => n.UserId == userId && n.QuestId == questId);
            var note = existing is null
                ? new KidNote(++snap.NextNoteId, userId, questId, trimmed, utcNow)
                : existing with { Text = trimmed, UpdatedAtUtc = utcNow };
            snap.Notes.RemoveAll(n => n.UserId == userId && n.QuestId == questId);
            snap.Notes.Add(note);
            SaveLocked(snap);
            return Task.FromResult(note);
        }
    }

    public Task<IReadOnlyList<KidMentorQuestion>> GetMentorQuestionsAsync(int userId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var snap = LoadLocked();
            IReadOnlyList<KidMentorQuestion> list = snap.MentorQuestions
                .Where(q => q.UserId == userId)
                .OrderByDescending(q => q.CreatedAtUtc)
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<KidMentorQuestion> AddMentorQuestionAsync(
        int userId, string? questSlug, string? questTitle, string questionText, DateTime utcNow, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var snap = LoadLocked();
            var item = new KidMentorQuestion(
                ++snap.NextMentorQuestionId,
                userId,
                string.IsNullOrWhiteSpace(questSlug) ? null : questSlug.Trim(),
                string.IsNullOrWhiteSpace(questTitle) ? null : questTitle.Trim(),
                (questionText ?? string.Empty).Trim(),
                utcNow);
            snap.MentorQuestions.Add(item);
            SaveLocked(snap);
            return Task.FromResult(item);
        }
    }

    public Task<IReadOnlyList<KidCommunityPostRecord>> GetCommunityPostsAsync(CancellationToken ct = default)
    {
        lock (_gate)
        {
            var snap = LoadLocked();
            IReadOnlyList<KidCommunityPostRecord> list = snap.CommunityPosts
                .OrderByDescending(p => p.CreatedAtUtc)
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<KidCommunityPostRecord> AddCommunityPostAsync(
        int userId, string authorName, string authorInitials, string category, string title, string body, string? codeSnippet, DateTime utcNow, CancellationToken ct = default)
    {
        lock (_gate)
        {
            var snap = LoadLocked();
            var post = new KidCommunityPostRecord(
                ++snap.NextCommunityPostId,
                userId,
                authorName,
                authorInitials,
                category,
                title.Trim(),
                body.Trim(),
                string.IsNullOrWhiteSpace(codeSnippet) ? null : codeSnippet.Trim(),
                utcNow);
            snap.CommunityPosts.Add(post);
            SaveLocked(snap);
            return Task.FromResult(post);
        }
    }

    private Snapshot LoadLocked()
    {
        if (!File.Exists(_filePath))
            return new Snapshot();

        var json = File.ReadAllText(_filePath);
        return string.IsNullOrWhiteSpace(json)
            ? new Snapshot()
            : JsonSerializer.Deserialize<Snapshot>(json, JsonOptions) ?? new Snapshot();
    }

    private void SaveLocked(Snapshot snap)
    {
        var dir = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        File.WriteAllText(_filePath, JsonSerializer.Serialize(snap, JsonOptions));
    }
}

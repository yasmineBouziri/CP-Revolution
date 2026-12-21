using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using CpHub.Modules.KidsAdventure.Application;
using CpHub.Modules.KidsAdventure.Domain;

namespace CpHub.Modules.KidsAdventure.Infrastructure;

internal sealed class JsonAdventureCatalog : IAdventureCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private sealed record WorldRoot(
        IReadOnlyList<IntroBeat> IntroBeats,
        IReadOnlyList<WorldPlace> Places,
        IReadOnlyList<CompanionBio> Companions);

    private readonly WorldRoot _world;
    private readonly IReadOnlyList<QuestDefinition> _quests;
    private readonly IReadOnlyList<VillageLessonDefinition> _village;
    private readonly IReadOnlyList<TrainingProblemDefinition> _training;
    private readonly IReadOnlyList<CourseTrialDefinition> _courseTrials;

    public JsonAdventureCatalog()
    {
        _world = DeserializeResource<WorldRoot>("world.json");
        _quests = new[]
            {
                "course1-quests.json",
                "course2-quests.json",
                "course3-quests.json"
            }
            .SelectMany(DeserializeResource<List<QuestDefinition>>)
            .OrderBy(q => q.PlaceId)
            .ThenBy(q => q.Order)
            .ToList();
        _village = DeserializeResource<List<VillageLessonDefinition>>("village.json");
        _training = DeserializeResource<List<TrainingProblemDefinition>>("training-hall.json")
            .OrderBy(p => p.Order)
            .ToList();
        _courseTrials = DeserializeResource<List<CourseTrialDefinition>>("course-trials.json")
            .OrderBy(t => t.PlaceId)
            .ToList();
    }

    public IReadOnlyList<IntroBeat> GetIntroBeats() => _world.IntroBeats;

    public IReadOnlyList<WorldPlace> GetPlaces() => _world.Places;

    public IReadOnlyList<CompanionBio> GetCompanions() => _world.Companions;

    public IReadOnlyList<QuestDefinition> GetAllQuests() => _quests;

    public IReadOnlyList<QuestDefinition> GetQuestsForPlace(int placeId)
        => _quests.Where(q => q.PlaceId == placeId).ToList();

    public QuestDefinition? GetQuestBySlug(string slug)
        => _quests.FirstOrDefault(q => q.Slug.Equals(slug, StringComparison.OrdinalIgnoreCase));

    public QuestDefinition? GetQuestById(int questId)
        => _quests.FirstOrDefault(q => q.Id == questId);

    public IReadOnlyList<VillageLessonDefinition> GetVillageLessons() => _village;

    public IReadOnlyList<TrainingProblemDefinition> GetTrainingProblems() => _training;

    public TrainingProblemDefinition? GetTrainingProblem(string slug)
        => _training.FirstOrDefault(p => p.Slug.Equals(slug, StringComparison.OrdinalIgnoreCase));

    public IReadOnlyList<CourseTrialDefinition> GetCourseTrials() => _courseTrials;

    public CourseTrialDefinition? GetCourseTrial(string placeSlug)
        => _courseTrials.FirstOrDefault(t => t.PlaceSlug.Equals(placeSlug, StringComparison.OrdinalIgnoreCase));

    public CourseTrialDefinition? GetCourseTrialByPlaceId(int placeId)
        => _courseTrials.FirstOrDefault(t => t.PlaceId == placeId);

    private static T DeserializeResource<T>(string fileName)
    {
        var assembly = typeof(JsonAdventureCatalog).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith($".{fileName}", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Embedded kids data resource '{fileName}' not found.");

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Unable to open stream for '{resourceName}'.");

        return JsonSerializer.Deserialize<T>(stream, JsonOptions)
            ?? throw new InvalidOperationException($"Failed to deserialize '{fileName}'.");
    }
}

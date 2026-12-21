namespace CpHub.Modules.KidsAdventure.Domain;

public sealed record QuestProgressRecord(
    int UserId,
    int QuestId,
    int Stars,
    bool UsedHint,
    int Mistakes,
    bool RiddleSolved,
    DateTime CompletedAtUtc,
    bool ZeroLivesReviewed = false);

public sealed record KidNote(
    int Id,
    int UserId,
    int QuestId,
    string Text,
    DateTime UpdatedAtUtc);

public sealed record KidMentorQuestion(
    int Id,
    int UserId,
    string? QuestSlug,
    string? QuestTitle,
    string QuestionText,
    DateTime CreatedAtUtc,
    string? MentorName = null,
    string? MentorReplyText = null,
    DateTime? RepliedAtUtc = null);

public sealed record KidCommunityPostRecord(
    int Id,
    int UserId,
    string AuthorName,
    string AuthorInitials,
    string Category,
    string Title,
    string Body,
    string? CodeSnippet,
    DateTime CreatedAtUtc);

public sealed record KidAdventureProfile(
    int UserId,
    bool IntroSeen,
    int Lives,
    int HopeLight,
    IReadOnlyCollection<string> TrainingSolvedSlugs,
    string? SelectedPlaceSlug = null)
{
    public const int MaxLives = 3;
    public const int HopeLightGoal = 100;
}

public sealed record CourseTrialProgressRecord(
    int UserId,
    int PlaceId,
    string CurrentVariantId,
    int Attempts,
    int BestScore,
    int TotalPoints,
    bool Passed,
    DateTime UpdatedAtUtc);

public static class HopeLightRules
{
    public const int QuestPassReward = 4;
    public const int RiddleBonusReward = 1;
    public const int MaxCurrentCoursesGoal = 80;

    /// <summary>
    /// Computes aligned Hope Light (0..100). While future courses ("ComingSoon") exist,
    /// completing all current courses and Training Hall letters caps at 80% so 100% is
    /// only reached at the very end of all courses.
    /// </summary>
    public static int ComputeHopeLight(
        IReadOnlyList<QuestDefinition> allQuests,
        IReadOnlyList<QuestProgressRecord> progress,
        IReadOnlyList<TrainingProblemDefinition> trainingProblems,
        IReadOnlyCollection<string> solvedTrainingSlugs,
        bool hasUpcomingCourses,
        IReadOnlyList<CourseTrialDefinition>? courseTrials = null,
        IReadOnlyList<CourseTrialProgressRecord>? trialProgress = null)
    {
        var progressByQuest = progress.ToDictionary(p => p.QuestId);
        var earned = 0;

        foreach (var quest in allQuests)
        {
            if (progressByQuest.TryGetValue(quest.Id, out var rec) && rec.Stars >= 1)
            {
                earned += QuestPassReward;
                if (rec.RiddleSolved)
                    earned += RiddleBonusReward;
            }
        }

        foreach (var problem in trainingProblems)
        {
            if (solvedTrainingSlugs.Contains(problem.Slug, StringComparer.OrdinalIgnoreCase))
                earned += problem.HopeLightReward;
        }

        if (courseTrials is not null && trialProgress is not null)
        {
            var passedPlaces = trialProgress.Where(t => t.Passed).Select(t => t.PlaceId).ToHashSet();
            foreach (var trial in courseTrials)
            {
                if (passedPlaces.Contains(trial.PlaceId))
                    earned += trial.HopeLightReward;
            }
        }

        var cap = hasUpcomingCourses ? MaxCurrentCoursesGoal : KidAdventureProfile.HopeLightGoal;
        return Math.Clamp(earned, 0, cap);
    }
}

public static class StarRules
{
    /// <summary>
    /// 1 star: spell passes.
    /// 2 stars: no hint used and at most one mistake.
    /// 3 stars: 2-star criteria plus optional master's riddle solved.
    /// </summary>
    public static int ComputeStars(bool spellPassed, bool usedHint, int mistakes, bool riddleSolved)
    {
        if (!spellPassed)
            return 0;

        var earnedTwo = !usedHint && mistakes <= 1;
        if (!earnedTwo)
            return 1;

        return riddleSolved ? 3 : 2;
    }
}

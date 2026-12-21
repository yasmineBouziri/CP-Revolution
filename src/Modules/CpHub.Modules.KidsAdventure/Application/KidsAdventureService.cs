using CpHub.Contracts;
using CpHub.Modules.KidsAdventure.Domain;
using CpHub.Modules.KidsAdventure.Web;
using CpHub.Modules.KidsAdventure.Web.ViewModels;
using CpHub.SharedKernel;
using CpHub.UiKit.ViewModels;

namespace CpHub.Modules.KidsAdventure.Application;

internal sealed class KidsAdventureService(
    IAdventureCatalog catalog,
    IKidsRepository repository,
    IKidsJudgeAdapter judgeAdapter,
    IEventBus eventBus,
    IClock clock,
    IUserDirectory? userDirectory = null) : IKidsAdventurePages
{
    private const int MedinaPlaceId = 1;

    public async Task<WorldMapVm> GetWorldMapAsync(
        int userId, string? selectedPlaceSlug = null, CancellationToken ct = default)
    {
        var profile = await repository.GetOrCreateProfileAsync(userId, ct);
        var progress = await repository.GetProgressAsync(userId, ct);
        var trialProgress = await repository.GetTrialProgressAsync(userId, ct);
        var places = catalog.GetPlaces();
        var companions = catalog.GetCompanions();

        var progressByQuest = progress.ToDictionary(p => p.QuestId);
        var trialsByPlace = trialProgress.ToDictionary(t => t.PlaceId);
        var status = BuildStatus(profile, progress, trialProgress);

        bool IsPlaceUnlocked(WorldPlace pl)
        {
            if (pl.Kind == PlaceKind.ComingSoon)
                return false;
            if (pl.RequiredQuestId is int reqQuestId &&
                !(progressByQuest.TryGetValue(reqQuestId, out var req) && req.Stars >= 1))
                return false;
            if (pl.RequiredTrialPlaceId is int reqTrialPlaceId &&
                !(trialsByPlace.TryGetValue(reqTrialPlaceId, out var reqTrial) && reqTrial.Passed))
                return false;
            return true;
        }

        bool IsPlaceCompleted(WorldPlace pl)
        {
            if (pl.Kind != PlaceKind.Course)
                return false;
            var pq = catalog.GetQuestsForPlace(pl.Id);
            if (pq.Count == 0 || !pq.All(q => progressByQuest.TryGetValue(q.Id, out var p) && p.Stars >= 1))
                return false;

            var trial = catalog.GetCourseTrialByPlaceId(pl.Id);
            return trial is null || (trialsByPlace.TryGetValue(pl.Id, out var tr) && tr.Passed);
        }

        var coursePlaces = places.Where(p => p.Kind == PlaceKind.Course).ToList();
        var activeCourse = coursePlaces.FirstOrDefault(p => IsPlaceUnlocked(p) && !IsPlaceCompleted(p))
                           ?? coursePlaces.LastOrDefault(IsPlaceUnlocked)
                           ?? places[0];

        WorldPlace focusedCourse;
        if (!string.IsNullOrWhiteSpace(selectedPlaceSlug))
        {
            var matched = coursePlaces.FirstOrDefault(
                p => p.Slug.Equals(selectedPlaceSlug, StringComparison.OrdinalIgnoreCase) && IsPlaceUnlocked(p));
            focusedCourse = matched ?? activeCourse;
            if (matched is not null &&
                !string.Equals(profile.SelectedPlaceSlug, matched.Slug, StringComparison.OrdinalIgnoreCase))
            {
                profile = profile with { SelectedPlaceSlug = matched.Slug };
                await repository.SaveProfileAsync(profile, ct);
            }
        }
        else if (!string.IsNullOrWhiteSpace(profile.SelectedPlaceSlug))
        {
            focusedCourse = coursePlaces.FirstOrDefault(
                p => p.Slug.Equals(profile.SelectedPlaceSlug, StringComparison.OrdinalIgnoreCase) && IsPlaceUnlocked(p))
                ?? activeCourse;
        }
        else
        {
            focusedCourse = activeCourse;
        }

        var focusedQuests = catalog.GetQuestsForPlace(focusedCourse.Id);
        var questRows = BuildQuestRows(focusedQuests, progressByQuest, trialsByPlace);
        var course1Done = progressByQuest.TryGetValue(5, out var q5) && q5.Stars >= 1;

        var currentTrialDef = catalog.GetCourseTrialByPlaceId(focusedCourse.Id);
        CourseTrialSummaryVm? currentTrialSummary = null;
        if (currentTrialDef is not null)
        {
            var allQuestsDone = focusedQuests.Count > 0 &&
                                focusedQuests.All(q => progressByQuest.TryGetValue(q.Id, out var pr) && pr.Stars >= 1);
            trialsByPlace.TryGetValue(focusedCourse.Id, out var trialRec);
            var variantTotal = currentTrialDef.Variants.FirstOrDefault()?.Items.Sum(i => i.Points) ?? 0;

            currentTrialSummary = new CourseTrialSummaryVm(
                focusedCourse.Id,
                focusedCourse.Slug,
                currentTrialDef.TrialTitle,
                currentTrialDef.FormatBadge,
                IsUnlocked: allQuestsDone,
                IsPassed: trialRec?.Passed ?? false,
                BestScore: trialRec?.BestScore ?? 0,
                TotalPoints: trialRec?.TotalPoints ?? variantTotal,
                Attempts: trialRec?.Attempts ?? 0,
                TrialUrl: allQuestsDone ? $"/kids/courses/{focusedCourse.Slug}/trial" : null,
                StoryUrl: trialRec?.Passed == true ? $"/kids/courses/{focusedCourse.Slug}/story" : null);
        }

        var nonVillageOrder = 0;
        var displayOrderByPlaceId = new Dictionary<int, int>();
        foreach (var pl in places)
        {
            if (pl.Kind == PlaceKind.Village)
            {
                displayOrderByPlaceId[pl.Id] = 0;
            }
            else
            {
                nonVillageOrder++;
                displayOrderByPlaceId[pl.Id] = nonVillageOrder;
            }
        }

        var placeNodes = places.Select(pl =>
        {
            var unlocked = IsPlaceUnlocked(pl);
            var completed = IsPlaceCompleted(pl);
            var isCurrent = pl.Id == focusedCourse.Id;
            var isActiveObj = pl.Id == activeCourse.Id;

            string? url = pl.Kind switch
            {
                PlaceKind.Village when unlocked => "/kids/village",
                PlaceKind.Course when unlocked => $"/kids?place={pl.Slug}",
                _ => null
            };

            return new WorldPlaceNodeVm(
                pl.Id, displayOrderByPlaceId[pl.Id], pl.Slug, pl.Title, pl.Subtitle, pl.Kind,
                IsCurrent: isCurrent,
                IsUnlocked: unlocked,
                IsCompleted: completed,
                pl.CompanionMascot,
                url,
                IsActiveObjective: isActiveObj);
        }).ToList();

        var party = BuildParty(companions, progressByQuest);
        var unlockedNames = party.Where(p => p.IsUnlocked).Select(p => p.Name).ToList();
        var lockedNames = party.Where(p => !p.IsUnlocked).Select(p => p.Name).ToList();
        var partySummary = lockedNames.Count == 0
            ? "All four friends travel together across Tunisia!"
            : unlockedNames.Count == 1
                ? "Zitouna-bot, Tech-Fennec and Felfel join along the way."
                : $"{string.Join(" & ", unlockedNames)} are travelling together! {string.Join(" & ", lockedNames)} join ahead.";

        var trainingNote = course1Done
            ? "The Training hall is open! Read the letters from home."
            : "The Training hall opens after the Clock Tower.";

        return new WorldMapVm(
            status,
            ShowIntroPrompt: !profile.IntroSeen,
            placeNodes,
            CurrentPlaceOrder: displayOrderByPlaceId[focusedCourse.Id],
            CurrentPlaceTitle: focusedCourse.Title,
            questRows,
            TrainingHallUnlocked: course1Done,
            TrainingHallNote: trainingNote,
            party,
            partySummary,
            currentTrialSummary,
            focusedCourse.Slug);
    }

    public async Task<IntroStoryVm> GetIntroAsync(int userId, CancellationToken ct = default)
    {
        var profile = await repository.GetOrCreateProfileAsync(userId, ct);
        var progress = await repository.GetProgressAsync(userId, ct);
        return new IntroStoryVm(BuildStatus(profile, progress), catalog.GetIntroBeats());
    }

    public async Task MarkIntroSeenAsync(int userId, CancellationToken ct = default)
    {
        var profile = await repository.GetOrCreateProfileAsync(userId, ct);
        if (!profile.IntroSeen)
        {
            await repository.SaveProfileAsync(profile with { IntroSeen = true }, ct);
        }
    }

    public async Task<Result<QuestSceneVm>> GetSceneAsync(int userId, string slug, CancellationToken ct = default)
    {
        var quest = catalog.GetQuestBySlug(slug);
        if (quest is null)
            return Result.Failure<QuestSceneVm>(new Error("quest.not_found", "Quest not found."));

        var profile = await repository.GetOrCreateProfileAsync(userId, ct);
        var progress = await repository.GetProgressAsync(userId, ct);
        var trialProgress = await repository.GetTrialProgressAsync(userId, ct);
        var progressByQuest = progress.ToDictionary(p => p.QuestId);
        var trialsByPlace = trialProgress.ToDictionary(t => t.PlaceId);

        if (!IsQuestUnlocked(quest, progressByQuest, trialsByPlace))
            return Result.Failure<QuestSceneVm>(new Error("quest.locked", "Finish the previous quest first."));

        return Result.Success(new QuestSceneVm(
            BuildStatus(profile, progress, trialProgress),
            quest.Id,
            quest.Slug,
            quest.StoryTitle,
            quest.ManuscriptPage,
            quest.IntroScene,
            $"/kids/quests/{quest.Slug}/manuscript",
            "/kids"));
    }

    public async Task<Result<ManuscriptPageVm>> GetManuscriptAsync(
        int userId, string slug, string? review = null, CancellationToken ct = default)
    {
        var quest = catalog.GetQuestBySlug(slug);
        if (quest is null)
            return Result.Failure<ManuscriptPageVm>(new Error("quest.not_found", "Quest not found."));

        var profile = await repository.GetOrCreateProfileAsync(userId, ct);
        var progress = await repository.GetProgressAsync(userId, ct);
        var trialProgress = await repository.GetTrialProgressAsync(userId, ct);
        var progressByQuest = progress.ToDictionary(p => p.QuestId);
        var trialsByPlace = trialProgress.ToDictionary(t => t.PlaceId);
        if (!IsQuestUnlocked(quest, progressByQuest, trialsByPlace))
            return Result.Failure<ManuscriptPageVm>(new Error("quest.locked", "Finish the previous quest first."));

        var note = await repository.GetNoteAsync(userId, quest.Id, ct);
        var allQuests = catalog.GetQuestsForPlace(quest.PlaceId);
        var lessons = allQuests.Select(q =>
        {
            var done = progressByQuest.TryGetValue(q.Id, out var p) && p.Stars >= 1;
            var unlocked = IsQuestUnlocked(q, progressByQuest, trialsByPlace);
            return new CourseLessonNavVm(
                q.Order,
                q.Slug,
                q.Manuscript.PedagogicalTitle,
                IsCurrent: q.Id == quest.Id,
                IsDone: done,
                IsUnlocked: unlocked,
                unlocked ? $"/kids/quests/{q.Slug}/manuscript" : null);
        }).ToList();

        var courseNumber = quest.PlaceId switch
        {
            1 => 1,
            3 => 2,
            5 => 3,
            _ => 1
        };

        var reviewNotice = string.Equals(review, "lives", StringComparison.OrdinalIgnoreCase)
            ? "You ran out of hearts! Let's review the manuscript together — your 3 hearts have been refilled so you can try the spell again whenever you're ready."
            : null;

        var m = quest.Manuscript;
        return Result.Success(new ManuscriptPageVm(
            BuildStatus(profile, progress, trialProgress),
            quest.Id,
            quest.Slug,
            $"Course {courseNumber}",
            m.PageNumber,
            m.PedagogicalTitle,
            m.Summary,
            m.AnalogyTitle,
            m.AnalogyText,
            m.Sections ?? Array.Empty<ManuscriptSection>(),
            new CodePanelVm(m.CodeLanguage, m.CodeExample),
            m.LineByLine ?? Array.Empty<CodeLineGuide>(),
            m.ThinkPrompt,
            new StickyNotePadVm(m.PedagogicalTitle, note?.Text ?? string.Empty, note is null ? "Ready" : "Saved"),
            m.Resources,
            lessons,
            $"/kids/quests/{quest.Slug}/puzzle",
            $"/kids/quests/{quest.Slug}/scene",
            $"/kids/quests/{quest.Slug}/note",
            reviewNotice));
    }

    public async Task<Result<KidNote>> SaveNoteAsync(int userId, string slug, string text, CancellationToken ct = default)
    {
        var quest = catalog.GetQuestBySlug(slug);
        if (quest is null)
            return Result.Failure<KidNote>(new Error("quest.not_found", "Quest not found."));

        var saved = await repository.UpsertNoteAsync(userId, quest.Id, text, clock.UtcNow, ct);
        return Result.Success(saved);
    }

    public async Task<Result<QuestPuzzleVm>> GetPuzzleAsync(int userId, string slug, CancellationToken ct = default)
    {
        var quest = catalog.GetQuestBySlug(slug);
        if (quest is null)
            return Result.Failure<QuestPuzzleVm>(new Error("quest.not_found", "Quest not found."));

        var profile = await repository.GetOrCreateProfileAsync(userId, ct);
        var progress = await repository.GetProgressAsync(userId, ct);
        var trialProgress = await repository.GetTrialProgressAsync(userId, ct);
        var progressByQuest = progress.ToDictionary(p => p.QuestId);
        var trialsByPlace = trialProgress.ToDictionary(t => t.PlaceId);
        if (!IsQuestUnlocked(quest, progressByQuest, trialsByPlace))
            return Result.Failure<QuestPuzzleVm>(new Error("quest.locked", "Finish the previous quest first."));

        return Result.Success(new QuestPuzzleVm(
            BuildStatus(profile, progress, trialProgress),
            quest.Id,
            quest.Slug,
            quest.StoryTitle,
            quest.Puzzle.Title,
            quest.Puzzle.Prompt,
            quest.Puzzle.Options,
            quest.Puzzle.Questions ?? Array.Empty<PuzzleQuestion>(),
            $"/kids/quests/{quest.Slug}/puzzle/check",
            $"/kids/quests/{quest.Slug}/manuscript",
            $"/kids/quests/{quest.Slug}/spell"));
    }

    public async Task<(bool Passed, string Message)> CheckPuzzleAsync(
        string slug, int selectedIndex, int? questionIndex = null)
    {
        var quest = catalog.GetQuestBySlug(slug);
        if (quest is null)
            return (false, "Quest not found.");

        if (questionIndex is int qi && quest.Puzzle.Questions is { Count: > 0 } questions)
        {
            if (qi < 0 || qi >= questions.Count)
                return (false, "Question not found.");

            var q = questions[qi];
            var qOk = selectedIndex == q.CorrectOptionIndex;
            return (qOk, qOk ? q.SuccessMessage : q.RetryHint);
        }

        var ok = selectedIndex == quest.Puzzle.CorrectOptionIndex;
        return (ok, ok ? quest.Puzzle.SuccessMessage : quest.Puzzle.RetryHint);
    }

    public Task<Result<QuestSpellVm>> GetSpellAsync(
        int userId, string slug, bool retake = false, CancellationToken ct = default)
        => BuildSpellVmAsync(userId, slug, currentChoice: null, retake: retake, ct: ct);

    private async Task<Result<QuestSpellVm>> BuildSpellVmAsync(
        int userId,
        string slug,
        string? currentChoice = null,
        string? activeHintTier = null,
        string? feedbackTitle = null,
        IReadOnlyList<SpellTestRowVm>? tests = null,
        int? litLanternCount = null,
        string? riddleFeedback = null,
        bool riddleCorrect = false,
        bool retake = false,
        bool justChecked = false,
        bool redirectToManuscriptForReview = false,
        CancellationToken ct = default)
    {
        var quest = catalog.GetQuestBySlug(slug);
        if (quest is null)
            return Result.Failure<QuestSpellVm>(new Error("quest.not_found", "Quest not found."));

        var profile = await repository.GetOrCreateProfileAsync(userId, ct);
        var progress = await repository.GetProgressAsync(userId, ct);
        var trialProgress = await repository.GetTrialProgressAsync(userId, ct);
        var progressByQuest = progress.ToDictionary(p => p.QuestId);
        var trialsByPlace = trialProgress.ToDictionary(t => t.PlaceId);
        if (!IsQuestUnlocked(quest, progressByQuest, trialsByPlace))
            return Result.Failure<QuestSpellVm>(new Error("quest.locked", "Finish the previous quest first."));

        progressByQuest.TryGetValue(quest.Id, out var qProg);
        var stars = qProg?.Stars ?? 0;
        var passed = !retake && stars >= 1;

        string? hintText = activeHintTier?.ToLowerInvariant() switch
        {
            "nudge" => quest.Spell.Hints.Nudge,
            "clue" => quest.Spell.Hints.Clue,
            "almost" => quest.Spell.Hints.Almost,
            _ => null
        };

        var nextQuestInPlace = catalog.GetQuestsForPlace(quest.PlaceId)
            .FirstOrDefault(q => q.Order == quest.Order + 1);
        var placeTrial = nextQuestInPlace is null ? catalog.GetCourseTrialByPlaceId(quest.PlaceId) : null;
        var nextUrl = stars >= 1
            ? nextQuestInPlace is not null
                ? $"/kids/quests/{nextQuestInPlace.Slug}/scene"
                : placeTrial is not null
                    ? $"/kids/courses/{placeTrial.PlaceSlug}/trial"
                    : null
            : null;
        var nextTitle = nextQuestInPlace?.StoryTitle ?? placeTrial?.TrialTitle;

        var blanks = quest.Spell.Blanks ?? Array.Empty<SpellBlankSlot>();
        IReadOnlyList<string?> currentBlankChoices = Array.Empty<string?>();
        if (blanks.Count > 0)
        {
            if (!string.IsNullOrWhiteSpace(currentChoice))
            {
                var parts = currentChoice.Split("||", StringSplitOptions.None);
                currentBlankChoices = blanks
                    .Select((b, idx) => idx < parts.Length && !string.IsNullOrWhiteSpace(parts[idx]) ? parts[idx] : null)
                    .ToList();
            }
            else if (passed)
            {
                currentBlankChoices = blanks.Select(b => (string?)b.ExpectedValue).ToList();
            }
            else
            {
                currentBlankChoices = Enumerable.Repeat<string?>(null, blanks.Count).ToList();
            }
        }

        var expectedDoorText = quest.Spell.Tests.FirstOrDefault()?.ExpectedOutput ?? quest.Spell.ExpectedValue;
        var effectiveChoice = retake ? null : (currentChoice ?? (passed ? quest.Spell.ExpectedValue : null));
        string doorDisplayText;
        if (passed && (!justChecked || tests?.All(t => t.Passed) != false))
        {
            doorDisplayText = expectedDoorText;
        }
        else if (justChecked && tests is { Count: > 0 } && !tests.All(t => t.Passed))
        {
            doorDisplayText = FormatAttemptForDoor(quest, currentChoice);
        }
        else
        {
            doorDisplayText = "cout << \"?\"";
        }

        var showRiddleSolved = qProg?.RiddleSolved ?? false;
        var effectiveRiddleFeedback = riddleFeedback ?? (showRiddleSolved ? quest.Spell.Riddle.Explanation : null);
        var effectiveRiddleCorrect = riddleCorrect || showRiddleSolved;

        return Result.Success(new QuestSpellVm(
            BuildStatus(profile, progress, trialProgress),
            quest.Id,
            quest.Slug,
            quest.StoryTitle,
            quest.Spell.SceneKind,
            quest.Spell.MascotKey,
            quest.Spell.MascotPrompt,
            quest.Spell.CodeBeforeBlank,
            quest.Spell.CodeAfterBlank,
            quest.Spell.BlankPlaceholder,
            effectiveChoice,
            quest.Spell.Choices,
            quest.Spell.CodeTemplate,
            blanks,
            currentBlankChoices,
            stars,
            passed,
            qProg?.UsedHint ?? false,
            qProg?.Mistakes ?? 0,
            showRiddleSolved,
            litLanternCount ?? (passed ? 3 : 0),
            retake ? null : (feedbackTitle ?? (passed ? quest.Spell.SuccessHeadline : null)),
            retake ? Array.Empty<SpellTestRowVm>() : (tests ?? Array.Empty<SpellTestRowVm>()),
            quest.Spell.Hints,
            activeHintTier,
            hintText,
            quest.Spell.Riddle,
            effectiveRiddleFeedback,
            effectiveRiddleCorrect,
            quest.ToolboxCard,
            nextUrl,
            nextTitle,
            TrainingUnlockedNow: quest.Id == 5 && stars >= 1,
            $"/kids/quests/{quest.Slug}/manuscript",
            $"/kids/quests/{quest.Slug}/spell/run",
            $"/kids/quests/{quest.Slug}/spell/hint",
            $"/kids/quests/{quest.Slug}/spell/riddle",
            JustChecked: justChecked,
            IsRetaking: retake,
            RedirectToManuscriptForReview: redirectToManuscriptForReview,
            DoorDisplayText: doorDisplayText,
            RetakeUrl: $"/kids/quests/{quest.Slug}/spell?retake=true",
            PuzzleUrl: $"/kids/quests/{quest.Slug}/puzzle"));
    }

    public async Task<Result<QuestSpellVm>> RunSpellAsync(
        int userId, string slug, string answerValue, CancellationToken ct = default)
    {
        var quest = catalog.GetQuestBySlug(slug);
        if (quest is null)
            return Result.Failure<QuestSpellVm>(new Error("quest.not_found", "Quest not found."));

        var progress = await repository.GetProgressAsync(userId, ct);
        var trialProgress = await repository.GetTrialProgressAsync(userId, ct);
        var progressByQuest = progress.ToDictionary(p => p.QuestId);
        var trialsByPlace = trialProgress.ToDictionary(t => t.PlaceId);
        if (!IsQuestUnlocked(quest, progressByQuest, trialsByPlace))
            return Result.Failure<QuestSpellVm>(new Error("quest.locked", "Finish the previous quest first."));

        var profile = await repository.GetOrCreateProfileAsync(userId, ct);
        progressByQuest.TryGetValue(quest.Id, out var existing);
        var wasAlreadyPassed = existing is not null && existing.Stars >= 1;

        var eval = await judgeAdapter.EvaluateSpellAsync(quest, answerValue, ct);
        var usedHint = existing?.UsedHint ?? false;
        var mistakes = existing?.Mistakes ?? 0;
        var riddleSolved = existing?.RiddleSolved ?? false;
        var zeroLivesReviewed = existing?.ZeroLivesReviewed ?? false;
        var redirectForReview = false;

        if (!eval.Passed)
        {
            mistakes++;
            var nextLives = Math.Max(0, profile.Lives - 1);
            if (nextLives == 0 && !zeroLivesReviewed)
            {
                zeroLivesReviewed = true;
                redirectForReview = true;
                await repository.SaveProfileAsync(profile with { Lives = KidAdventureProfile.MaxLives }, ct);
            }
            else
            {
                await repository.SaveProfileAsync(profile with { Lives = nextLives }, ct);
            }

            await repository.UpsertQuestProgressAsync(new QuestProgressRecord(
                userId,
                quest.Id,
                existing?.Stars ?? 0,
                usedHint,
                mistakes,
                riddleSolved,
                existing?.CompletedAtUtc ?? clock.UtcNow,
                zeroLivesReviewed), ct);
        }
        else
        {
            var stars = StarRules.ComputeStars(true, usedHint, mistakes, riddleSolved);
            var bestStars = Math.Max(existing?.Stars ?? 0, stars);

            await repository.UpsertQuestProgressAsync(new QuestProgressRecord(
                userId,
                quest.Id,
                bestStars,
                usedHint,
                mistakes,
                riddleSolved,
                existing?.CompletedAtUtc ?? clock.UtcNow,
                zeroLivesReviewed), ct);

            var updatedProgress = await repository.GetProgressAsync(userId, ct);
            var syncedHope = ComputeAlignedHopeLight(profile, updatedProgress, trialProgress);
            var lifeRefill = Math.Min(KidAdventureProfile.MaxLives, Math.Max(1, profile.Lives + (wasAlreadyPassed ? 0 : 1)));
            await repository.SaveProfileAsync(profile with
            {
                HopeLight = syncedHope,
                Lives = lifeRefill
            }, ct);

            if (!wasAlreadyPassed || bestStars > (existing?.Stars ?? 0))
                await eventBus.PublishAsync(new QuestCompleted(userId, quest.Id, bestStars), ct);
        }

        var testRows = eval.Tests.Select(t => new SpellTestRowVm(t.Name, t.Passed, t.Hidden, t.Message)).ToList();
        return await BuildSpellVmAsync(
            userId,
            slug,
            currentChoice: answerValue,
            activeHintTier: eval.Passed ? null : "nudge",
            feedbackTitle: eval.FeedbackTitle,
            tests: testRows,
            litLanternCount: eval.LitLanternCount,
            retake: !eval.Passed && wasAlreadyPassed,
            justChecked: true,
            redirectToManuscriptForReview: redirectForReview,
            ct: ct);
    }

    private static string FormatAttemptForDoor(QuestDefinition quest, string? answerValue)
    {
        if (string.IsNullOrWhiteSpace(answerValue))
            return "(empty spell)";

        if (quest.Spell.Blanks is { Count: > 0 })
        {
            var parts = answerValue.Split("||", StringSplitOptions.None)
                .Select(p => string.IsNullOrWhiteSpace(p) ? "___" : p.Trim())
                .ToArray();
            return string.Join(" | ", parts);
        }

        return answerValue.Trim();
    }

    public async Task<Result<QuestSpellVm>> RevealHintAsync(
        int userId, string slug, string tier, CancellationToken ct = default)
    {
        var quest = catalog.GetQuestBySlug(slug);
        if (quest is null)
            return Result.Failure<QuestSpellVm>(new Error("quest.not_found", "Quest not found."));

        var progress = await repository.GetProgressAsync(userId, ct);
        var trialProgress = await repository.GetTrialProgressAsync(userId, ct);
        var progressByQuest = progress.ToDictionary(p => p.QuestId);
        var trialsByPlace = trialProgress.ToDictionary(t => t.PlaceId);
        if (!IsQuestUnlocked(quest, progressByQuest, trialsByPlace))
            return Result.Failure<QuestSpellVm>(new Error("quest.locked", "Finish the previous quest first."));

        progressByQuest.TryGetValue(quest.Id, out var existing);
        await repository.UpsertQuestProgressAsync(new QuestProgressRecord(
            userId,
            quest.Id,
            existing?.Stars ?? 0,
            UsedHint: true,
            existing?.Mistakes ?? 0,
            existing?.RiddleSolved ?? false,
            existing?.CompletedAtUtc ?? clock.UtcNow), ct);

        return await BuildSpellVmAsync(userId, slug, activeHintTier: tier, ct: ct);
    }

    public async Task<Result<QuestSpellVm>> SolveRiddleAsync(
        int userId, string slug, int selectedIndex, CancellationToken ct = default)
    {
        var quest = catalog.GetQuestBySlug(slug);
        if (quest is null)
            return Result.Failure<QuestSpellVm>(new Error("quest.not_found", "Quest not found."));

        var progress = await repository.GetProgressAsync(userId, ct);
        var trialProgress = await repository.GetTrialProgressAsync(userId, ct);
        var progressByQuest = progress.ToDictionary(p => p.QuestId);
        var trialsByPlace = trialProgress.ToDictionary(t => t.PlaceId);
        if (!IsQuestUnlocked(quest, progressByQuest, trialsByPlace))
            return Result.Failure<QuestSpellVm>(new Error("quest.locked", "Finish the previous quest first."));

        progressByQuest.TryGetValue(quest.Id, out var existing);
        var correct = selectedIndex == quest.Spell.Riddle.CorrectIndex;

        if (correct && existing is not null && existing.Stars >= 1)
        {
            var newStars = StarRules.ComputeStars(true, existing.UsedHint, existing.Mistakes, riddleSolved: true);
            var bestStars = Math.Max(existing.Stars, newStars);
            await repository.UpsertQuestProgressAsync(existing with
            {
                RiddleSolved = true,
                Stars = bestStars
            }, ct);

            var updatedProgress = await repository.GetProgressAsync(userId, ct);
            var profile = await repository.GetOrCreateProfileAsync(userId, ct);
            await repository.SaveProfileAsync(profile with
            {
                HopeLight = ComputeAlignedHopeLight(profile, updatedProgress, trialProgress)
            }, ct);

            if (bestStars > existing.Stars)
                await eventBus.PublishAsync(new QuestCompleted(userId, quest.Id, bestStars), ct);
        }

        var feedback = correct
            ? quest.Spell.Riddle.Explanation
            : "Good guess! Think about how many times the condition is true and try another choice.";

        return await BuildSpellVmAsync(
            userId,
            slug,
            riddleFeedback: feedback,
            riddleCorrect: correct,
            ct: ct);
    }

    public async Task<BackpackVm> GetBackpackAsync(int userId, CancellationToken ct = default)
    {
        var profile = await repository.GetOrCreateProfileAsync(userId, ct);
        var progress = await repository.GetProgressAsync(userId, ct);
        var trialProgress = await repository.GetTrialProgressAsync(userId, ct);
        var progressByQuest = progress.ToDictionary(p => p.QuestId);
        var trialsByPlace = trialProgress.ToDictionary(t => t.PlaceId);
        var quests = catalog.GetAllQuests();

        var manuscripts = quests
            .Where(q => IsQuestUnlocked(q, progressByQuest, trialsByPlace))
            .Select(q =>
            {
                var courseNum = q.PlaceId switch { 1 => 1, 3 => 2, 5 => 3, _ => 1 };
                var done = progressByQuest.TryGetValue(q.Id, out var p) && p.Stars >= 1;
                return new KidManuscriptSummaryVm(
                    q.Id,
                    $"Course {courseNum}",
                    q.Manuscript.PageNumber,
                    q.Manuscript.PedagogicalTitle,
                    q.StoryTitle,
                    q.Manuscript.Summary,
                    done,
                    $"/kids/quests/{q.Slug}/manuscript");
            })
            .ToList();

        var cards = quests
            .Where(q => progressByQuest.TryGetValue(q.Id, out var p) && p.Stars >= 1)
            .Select(q => q.ToolboxCard)
            .ToList();

        var notes = (await repository.GetNotesAsync(userId, ct))
            .Where(n => !string.IsNullOrWhiteSpace(n.Text))
            .Select(n =>
            {
                var q = catalog.GetQuestById(n.QuestId);
                return new KidNoteSummaryVm(
                    n.QuestId,
                    q?.Manuscript.PedagogicalTitle ?? $"Lesson {n.QuestId}",
                    n.Text,
                    q is null ? "/kids" : $"/kids/quests/{q.Slug}/manuscript");
            })
            .ToList();

        var party = BuildParty(catalog.GetCompanions(), progressByQuest);
        return new BackpackVm(BuildStatus(profile, progress, trialProgress), manuscripts, cards, quests.Count, notes, party);
    }

    public async Task<VillageVm> GetVillageAsync(int userId, CancellationToken ct = default)
    {
        var profile = await repository.GetOrCreateProfileAsync(userId, ct);
        var progress = await repository.GetProgressAsync(userId, ct);
        var trialProgress = await repository.GetTrialProgressAsync(userId, ct);
        return new VillageVm(BuildStatus(profile, progress, trialProgress), catalog.GetVillageLessons());
    }

    public async Task<TrainingHallVm> GetTrainingHallAsync(
        int userId, string? selectedSlug = null, CancellationToken ct = default)
    {
        var profile = await repository.GetOrCreateProfileAsync(userId, ct);
        var progress = await repository.GetProgressAsync(userId, ct);
        var trialProgress = await repository.GetTrialProgressAsync(userId, ct);
        var clockTowerDone = progress.Any(p => p.QuestId == 5 && p.Stars >= 1);

        var letters = catalog.GetTrainingProblems()
            .Select(p => new TrainingLetterVm(
                p.Slug,
                p.Order,
                p.LetterFrom,
                p.LetterTitle,
                p.LetterBody,
                p.ProblemTitle,
                p.ProblemPrompt,
                p.StarterCode,
                p.SampleInput,
                p.ExpectedOutput,
                p.Hint,
                p.HopeLightReward,
                profile.TrainingSolvedSlugs.Contains(p.Slug),
                new IdeShellVm("C++17", p.StarterCode, p.SampleInput, RunActionUrl: "/kids/training/run", SubmitActionUrl: "/kids/training/submit", DemoMode: false)))
            .ToList();

        var selectedLetter = string.IsNullOrWhiteSpace(selectedSlug)
            ? null
            : letters.FirstOrDefault(l => l.Slug.Equals(selectedSlug, StringComparison.OrdinalIgnoreCase));

        return new TrainingHallVm(
            BuildStatus(profile, progress, trialProgress),
            IsUnlocked: clockTowerDone,
            letters,
            selectedLetter,
            "/kids/training/run",
            "/kids/training/submit");
    }

    public async Task<TrainingRunOutcome> RunTrainingAsync(
        int userId, string slug, string sourceCode, string customInput, CancellationToken ct = default)
    {
        var problem = catalog.GetTrainingProblem(slug);
        if (problem is null)
            return new TrainingRunOutcome(false, false, "", "Letter not found", "Pick one of the letters from home.");

        var effectiveProblem = string.IsNullOrWhiteSpace(customInput)
            ? problem
            : problem with { SampleInput = customInput };
        return await judgeAdapter.EvaluateTrainingAsync(userId, effectiveProblem, sourceCode, isSubmit: false, ct);
    }

    public async Task<TrainingRunOutcome> SubmitTrainingAsync(
        int userId, string slug, string sourceCode, CancellationToken ct = default)
    {
        var problem = catalog.GetTrainingProblem(slug);
        if (problem is null)
            return new TrainingRunOutcome(false, false, "", "Letter not found", "Pick one of the letters from home.");

        var outcome = await judgeAdapter.EvaluateTrainingAsync(userId, problem, sourceCode, isSubmit: true, ct);
        if (outcome.Passed)
        {
            var profile = await repository.GetOrCreateProfileAsync(userId, ct);
            if (!profile.TrainingSolvedSlugs.Contains(problem.Slug))
            {
                var updated = profile.TrainingSolvedSlugs.Append(problem.Slug).Distinct().ToList();
                var progress = await repository.GetProgressAsync(userId, ct);
                var trialProgress = await repository.GetTrialProgressAsync(userId, ct);
                var updatedProfile = profile with { TrainingSolvedSlugs = updated };
                await repository.SaveProfileAsync(updatedProfile with
                {
                    HopeLight = ComputeAlignedHopeLight(updatedProfile, progress, trialProgress)
                }, ct);
            }
        }

        return outcome;
    }

    public async Task<KidsCommunityVm> GetCommunityAsync(
        int userId, string? category = null, bool posted = false, CancellationToken ct = default)
    {
        var profile = await repository.GetOrCreateProfileAsync(userId, ct);
        var progress = await repository.GetProgressAsync(userId, ct);
        var trialProgress = await repository.GetTrialProgressAsync(userId, ct);
        var userSummary = userDirectory is null ? null : await userDirectory.GetAsync(userId, ct);
        var authorName = userSummary?.DisplayName ?? "Young Coder";
        var authorInitials = userSummary?.Initials ?? "KD";

        var savedPosts = await repository.GetCommunityPostsAsync(ct);
        var allKidsPosts = savedPosts.Select(p => new CommunityPostVm(
            AuthorName: p.AuthorName,
            AuthorInitials: p.AuthorInitials,
            AuthorLevel: LevelKey.Beginner,
            AuthorStage: 1,
            Category: p.Category,
            Age: FormatRelativeAge(p.CreatedAtUtc),
            Title: p.Title,
            Body: p.Body,
            Tags: ["kids-adventure"],
            Code: string.IsNullOrWhiteSpace(p.CodeSnippet) ? null : new CodePanelVm("C++17", p.CodeSnippet, false),
            HelpfulCount: 1,
            AnswersCount: 0,
            KidsVisible: true)).ToList();

        var categories = new[] { "All", "Help with a lesson", "Club events", "Tips & tricks" };
        var activeCategory = string.IsNullOrWhiteSpace(category) ||
                             !categories.Contains(category, StringComparer.OrdinalIgnoreCase)
            ? "All"
            : categories.First(c => c.Equals(category, StringComparison.OrdinalIgnoreCase));

        var filtered = activeCategory == "All"
            ? allKidsPosts
            : allKidsPosts.Where(p => p.Category.Equals(activeCategory, StringComparison.OrdinalIgnoreCase)).ToList();

        return new KidsCommunityVm(
            BuildStatus(profile, progress, trialProgress),
            filtered,
            categories,
            activeCategory,
            posted,
            authorName,
            authorInitials);
    }

    public async Task<KidsCommunityVm> CreateCommunityPostAsync(
        int userId, string category, string title, string body, string? codeSnippet, CancellationToken ct = default)
    {
        var userSummary = userDirectory is null ? null : await userDirectory.GetAsync(userId, ct);
        var authorName = userSummary?.DisplayName ?? "Young Coder";
        var authorInitials = userSummary?.Initials ?? "KD";

        if (!string.IsNullOrWhiteSpace(title) && !string.IsNullOrWhiteSpace(body))
        {
            var safeCategory = string.IsNullOrWhiteSpace(category) ? "Help with a lesson" : category.Trim();
            await repository.AddCommunityPostAsync(
                userId, authorName, authorInitials, safeCategory, title, body, codeSnippet, clock.UtcNow, ct);
        }

        return await GetCommunityAsync(userId, category: null, posted: true, ct: ct);
    }

    public async Task<AskMentorVm> GetAskMentorAsync(
        int userId, bool posted = false, string? question = null, CancellationToken ct = default)
    {
        var profile = await repository.GetOrCreateProfileAsync(userId, ct);
        var progress = await repository.GetProgressAsync(userId, ct);
        var trialProgress = await repository.GetTrialProgressAsync(userId, ct);
        var progressByQuest = progress.ToDictionary(p => p.QuestId);
        var trialsByPlace = trialProgress.ToDictionary(t => t.PlaceId);
        var quests = BuildQuestRows(catalog.GetAllQuests(), progressByQuest, trialsByPlace);
        var questions = await repository.GetMentorQuestionsAsync(userId, ct);
        return new AskMentorVm(BuildStatus(profile, progress, trialProgress), quests, questions, posted, question);
    }

    public async Task<AskMentorVm> SubmitMentorQuestionAsync(
        int userId, string? questSlug, string? question, CancellationToken ct = default)
    {
        var trimmed = (question ?? string.Empty).Trim();
        if (!string.IsNullOrWhiteSpace(trimmed))
        {
            var quest = string.IsNullOrWhiteSpace(questSlug) ? null : catalog.GetQuestBySlug(questSlug);
            await repository.AddMentorQuestionAsync(
                userId,
                quest?.Slug,
                quest?.StoryTitle,
                trimmed,
                clock.UtcNow,
                ct);
        }

        return await GetAskMentorAsync(userId, posted: !string.IsNullOrWhiteSpace(trimmed), question: trimmed, ct: ct);
    }

    public async Task<Result<CourseTrialPageVm>> GetCourseTrialAsync(
        int userId, string placeSlug, bool retake = false, CancellationToken ct = default)
    {
        var trial = catalog.GetCourseTrial(placeSlug);
        if (trial is null)
            return Result.Failure<CourseTrialPageVm>(new Error("trial.not_found", "Course test not found."));

        var profile = await repository.GetOrCreateProfileAsync(userId, ct);
        var progress = await repository.GetProgressAsync(userId, ct);
        var trialProgress = await repository.GetTrialProgressAsync(userId, ct);
        var progressByQuest = progress.ToDictionary(p => p.QuestId);

        if (!IsCourseQuestsComplete(trial.PlaceId, progressByQuest))
            return Result.Failure<CourseTrialPageVm>(new Error("trial.locked", "Finish every quest in this course first."));

        var existing = trialProgress.FirstOrDefault(t => t.PlaceId == trial.PlaceId);
        CourseTrialVariant activeVariant;

        if (retake || existing is null)
        {
            activeVariant = PickDifferentRandomVariant(trial, existing?.CurrentVariantId);
            var totalPoints = activeVariant.Items.Sum(i => i.Points);
            var saved = existing is null
                ? new CourseTrialProgressRecord(userId, trial.PlaceId, activeVariant.Id, 0, 0, totalPoints, false, clock.UtcNow)
                : existing with { CurrentVariantId = activeVariant.Id, TotalPoints = totalPoints, UpdatedAtUtc = clock.UtcNow };
            await repository.UpsertCourseTrialProgressAsync(saved, ct);
            trialProgress = await repository.GetTrialProgressAsync(userId, ct);
            existing = saved;
        }
        else
        {
            activeVariant = trial.Variants.FirstOrDefault(v => v.Id == existing.CurrentVariantId) ?? trial.Variants[0];
        }

        var starterCodes = activeVariant.Items
            .Where(i => i.Kind == CourseTrialItemKind.CodeProblem)
            .ToDictionary(i => i.Id, i => i.StarterCode ?? string.Empty);

        return Result.Success(new CourseTrialPageVm(
            BuildStatus(profile, progress, trialProgress),
            trial.PlaceId,
            trial.PlaceSlug,
            trial.CourseTitle,
            trial.TrialTitle,
            trial.FormatBadge,
            trial.Description,
            trial.PassingPercentage,
            activeVariant,
            existing.Attempts,
            existing.BestScore,
            activeVariant.Items.Sum(i => i.Points),
            AlreadyPassed: existing.Passed,
            JustSubmitted: false,
            SubmittedPassed: existing.Passed,
            LastScore: existing.BestScore,
            LastPercentage: 0,
            ItemResults: Array.Empty<CourseTrialItemResultVm>(),
            SubmittedQuizAnswers: new Dictionary<string, string>(),
            SubmittedBlankAnswers: new Dictionary<string, string[]>(),
            SubmittedCodeAnswers: starterCodes,
            SubmitUrl: $"/kids/courses/{trial.PlaceSlug}/trial/submit",
            RetakeUrl: $"/kids/courses/{trial.PlaceSlug}/trial?retake=true",
            TransitionStoryUrl: existing.Passed ? $"/kids/courses/{trial.PlaceSlug}/story" : null,
            BackToWorldUrl: $"/kids?place={trial.PlaceSlug}"));
    }

    public async Task<TrainingRunOutcome> RunCourseTrialProblemAsync(
        int userId, string placeSlug, string variantId, string itemId, string sourceCode, string customInput, CancellationToken ct = default)
    {
        var trial = catalog.GetCourseTrial(placeSlug);
        var variant = trial?.Variants.FirstOrDefault(v => v.Id == variantId);
        var item = variant?.Items.FirstOrDefault(i => i.Id == itemId && i.Kind == CourseTrialItemKind.CodeProblem);
        if (item is null)
            return new TrainingRunOutcome(false, false, "", "Problem not found", "Refresh the trial and try again.");

        var effectiveItem = string.IsNullOrWhiteSpace(customInput)
            ? item
            : item with { SampleInput = customInput };

        return await judgeAdapter.EvaluateCourseTrialProblemAsync(effectiveItem, sourceCode, ct);
    }

    public async Task<Result<CourseTrialPageVm>> SubmitCourseTrialAsync(
        int userId,
        string placeSlug,
        string? variantId,
        IReadOnlyDictionary<string, string> quizAnswers,
        IReadOnlyDictionary<string, string[]> blankAnswers,
        IReadOnlyDictionary<string, string> codeAnswers,
        CancellationToken ct = default)
    {
        var trial = catalog.GetCourseTrial(placeSlug);
        if (trial is null)
            return Result.Failure<CourseTrialPageVm>(new Error("trial.not_found", "Course test not found."));

        var profile = await repository.GetOrCreateProfileAsync(userId, ct);
        var progress = await repository.GetProgressAsync(userId, ct);
        var trialProgress = await repository.GetTrialProgressAsync(userId, ct);
        var progressByQuest = progress.ToDictionary(p => p.QuestId);

        if (!IsCourseQuestsComplete(trial.PlaceId, progressByQuest))
            return Result.Failure<CourseTrialPageVm>(new Error("trial.locked", "Finish every quest in this course first."));

        var existing = trialProgress.FirstOrDefault(t => t.PlaceId == trial.PlaceId);
        var variant = trial.Variants.FirstOrDefault(v => v.Id == variantId)
                      ?? trial.Variants.FirstOrDefault(v => v.Id == existing?.CurrentVariantId)
                      ?? trial.Variants[0];

        var results = new List<CourseTrialItemResultVm>(variant.Items.Count);
        var earnedPoints = 0;
        var totalPoints = 0;

        foreach (var item in variant.Items)
        {
            totalPoints += item.Points;
            if (item.Kind == CourseTrialItemKind.Quiz)
            {
                quizAnswers.TryGetValue(item.Id, out var raw);
                var ok = int.TryParse(raw, out var chosen) && chosen == item.CorrectOptionIndex;
                var pts = ok ? item.Points : 0;
                earnedPoints += pts;
                var rightOpt = item.Options is { Count: > 0 } && item.CorrectOptionIndex < item.Options.Count
                    ? item.Options[item.CorrectOptionIndex]
                    : string.Empty;
                results.Add(new CourseTrialItemResultVm(
                    item.Id, pts, item.Points, ok,
                    ok
                        ? $"Answered correctly! {item.Explanation}"
                        : $"Not quite. Right answer: \"{rightOpt}\". {item.Explanation}",
                    rightOpt));
            }
            else if (item.Kind == CourseTrialItemKind.CodeBlanks)
            {
                var blanks = item.Blanks ?? Array.Empty<SpellBlankSlot>();
                blankAnswers.TryGetValue(item.Id, out var submitted);
                var ok = blanks.Count > 0 && blanks.Select((b, idx) =>
                {
                    var actual = submitted is not null && idx < submitted.Length ? submitted[idx] : string.Empty;
                    return string.Equals(actual.Trim(), b.ExpectedValue.Trim(), StringComparison.Ordinal);
                }).All(x => x);

                var pts = ok ? item.Points : 0;
                earnedPoints += pts;
                var rightBlanks = string.Join(" | ", blanks.Select(b => b.ExpectedValue));
                results.Add(new CourseTrialItemResultVm(
                    item.Id, pts, item.Points, ok,
                    ok
                        ? "Answered correctly! Every blank fits cleanly."
                        : $"Wrong blank choice. Right answers: {rightBlanks}",
                    rightBlanks));
            }
            else
            {
                codeAnswers.TryGetValue(item.Id, out var src);
                var outcome = await judgeAdapter.EvaluateCourseTrialProblemAsync(item, src ?? string.Empty, ct);
                var pts = outcome.Passed ? item.Points : 0;
                earnedPoints += pts;
                var solutionGuide = $"Expected output: {item.ExpectedOutput}" +
                                    (string.IsNullOrWhiteSpace(item.Hint) ? "" : $" · Hint: {item.Hint}");
                results.Add(new CourseTrialItemResultVm(
                    item.Id, pts, item.Points, outcome.Passed,
                    outcome.Passed
                        ? $"Answered correctly! {outcome.FeedbackBody}"
                        : $"{outcome.FeedbackBody}",
                    solutionGuide));
            }
        }

        var pct = totalPoints > 0 ? (earnedPoints * 100) / totalPoints : 0;
        var passed = pct >= trial.PassingPercentage;

        // If failed, assign another random variant for the next retake immediately!
        var nextVariantId = passed
            ? variant.Id
            : PickDifferentRandomVariant(trial, variant.Id).Id;

        var record = new CourseTrialProgressRecord(
            userId,
            trial.PlaceId,
            nextVariantId,
            Attempts: (existing?.Attempts ?? 0) + 1,
            BestScore: Math.Max(existing?.BestScore ?? 0, earnedPoints),
            TotalPoints: totalPoints,
            Passed: (existing?.Passed ?? false) || passed,
            UpdatedAtUtc: clock.UtcNow);

        await repository.UpsertCourseTrialProgressAsync(record, ct);
        var updatedTrials = await repository.GetTrialProgressAsync(userId, ct);

        if (passed)
        {
            var nextCourse = catalog.GetPlaces()
                .FirstOrDefault(p => p.Kind == PlaceKind.Course && p.RequiredTrialPlaceId == trial.PlaceId);
            profile = profile with
            {
                HopeLight = ComputeAlignedHopeLight(profile, progress, updatedTrials),
                SelectedPlaceSlug = nextCourse?.Slug ?? profile.SelectedPlaceSlug
            };
            await repository.SaveProfileAsync(profile, ct);
        }

        return Result.Success(new CourseTrialPageVm(
            BuildStatus(profile, progress, updatedTrials),
            trial.PlaceId,
            trial.PlaceSlug,
            trial.CourseTitle,
            trial.TrialTitle,
            trial.FormatBadge,
            trial.Description,
            trial.PassingPercentage,
            variant,
            record.Attempts,
            record.BestScore,
            totalPoints,
            AlreadyPassed: record.Passed,
            JustSubmitted: true,
            SubmittedPassed: passed,
            LastScore: earnedPoints,
            LastPercentage: pct,
            ItemResults: results,
            SubmittedQuizAnswers: quizAnswers,
            SubmittedBlankAnswers: blankAnswers,
            SubmittedCodeAnswers: codeAnswers,
            SubmitUrl: $"/kids/courses/{trial.PlaceSlug}/trial/submit",
            RetakeUrl: $"/kids/courses/{trial.PlaceSlug}/trial?retake=true",
            TransitionStoryUrl: passed ? $"/kids/courses/{trial.PlaceSlug}/story?unlocked=true" : null,
            BackToWorldUrl: $"/kids?place={trial.PlaceSlug}"));
    }

    public async Task<Result<CourseTransitionStoryVm>> GetCourseTransitionStoryAsync(
        int userId, string placeSlug, bool justUnlocked = false, CancellationToken ct = default)
    {
        var trial = catalog.GetCourseTrial(placeSlug);
        if (trial is null)
            return Result.Failure<CourseTransitionStoryVm>(new Error("story.not_found", "Story not found."));

        var profile = await repository.GetOrCreateProfileAsync(userId, ct);
        var progress = await repository.GetProgressAsync(userId, ct);
        var trialProgress = await repository.GetTrialProgressAsync(userId, ct);
        var rec = trialProgress.FirstOrDefault(t => t.PlaceId == trial.PlaceId);
        if (rec is null || !rec.Passed)
            return Result.Failure<CourseTransitionStoryVm>(new Error("story.locked", "Pass the course trial first."));

        return Result.Success(new CourseTransitionStoryVm(
            BuildStatus(profile, progress, trialProgress),
            trial.PlaceSlug,
            trial.CourseTitle,
            trial.TransitionStory,
            justUnlocked,
            rec.BestScore,
            rec.TotalPoints,
            $"/kids?place={trial.PlaceSlug}"));
    }

    private bool IsCourseQuestsComplete(int placeId, IReadOnlyDictionary<int, QuestProgressRecord> progressByQuest)
    {
        var quests = catalog.GetQuestsForPlace(placeId);
        return quests.Count > 0 && quests.All(q => progressByQuest.TryGetValue(q.Id, out var p) && p.Stars >= 1);
    }

    private static CourseTrialVariant PickDifferentRandomVariant(CourseTrialDefinition trial, string? currentVariantId)
    {
        if (trial.Variants.Count <= 1)
            return trial.Variants[0];

        var candidates = string.IsNullOrWhiteSpace(currentVariantId)
            ? trial.Variants
            : trial.Variants.Where(v => !string.Equals(v.Id, currentVariantId, StringComparison.OrdinalIgnoreCase)).ToList();

        if (candidates.Count == 0)
            candidates = trial.Variants;

        return candidates[Random.Shared.Next(candidates.Count)];
    }

    private string FormatRelativeAge(DateTime utc)
    {
        var delta = clock.UtcNow - utc;
        if (delta.TotalMinutes < 2) return "Just now";
        if (delta.TotalHours < 1) return $"{(int)delta.TotalMinutes}m";
        if (delta.TotalDays < 1) return $"{(int)delta.TotalHours}h";
        return $"{(int)delta.TotalDays}d";
    }

    private int ComputeAlignedHopeLight(
        KidAdventureProfile profile,
        IReadOnlyList<QuestProgressRecord> progress,
        IReadOnlyList<CourseTrialProgressRecord>? trialProgress = null)
    {
        var hasUpcoming = catalog.GetPlaces().Any(p => p.Kind == PlaceKind.ComingSoon);
        return HopeLightRules.ComputeHopeLight(
            catalog.GetAllQuests(),
            progress,
            catalog.GetTrainingProblems(),
            profile.TrainingSolvedSlugs,
            hasUpcoming,
            catalog.GetCourseTrials(),
            trialProgress);
    }

    private KidsStatusBannerVm BuildStatus(
        KidAdventureProfile profile,
        IReadOnlyList<QuestProgressRecord> progress,
        IReadOnlyList<CourseTrialProgressRecord>? trialProgress = null)
    {
        var totalStars = progress.Sum(p => p.Stars);
        var zitouna = progress.Any(p => p.QuestId == 5 && p.Stars >= 1);
        var alignedHope = ComputeAlignedHopeLight(profile, progress, trialProgress);
        return new KidsStatusBannerVm(
            totalStars,
            profile.Lives,
            KidAdventureProfile.MaxLives,
            alignedHope,
            KidAdventureProfile.HopeLightGoal,
            zitouna);
    }

    private List<QuestRowVm> BuildQuestRows(
        IReadOnlyList<QuestDefinition> quests,
        IReadOnlyDictionary<int, QuestProgressRecord> progressByQuest,
        IReadOnlyDictionary<int, CourseTrialProgressRecord>? trialsByPlace = null)
    {
        var nextAssigned = false;
        var rows = new List<QuestRowVm>(quests.Count);

        foreach (var q in quests)
        {
            progressByQuest.TryGetValue(q.Id, out var p);
            var stars = p?.Stars ?? 0;

            if (stars >= 1)
            {
                rows.Add(new QuestRowVm(
                    q.Id, q.Order, q.Slug, q.StoryTitle,
                    $"{stars} {(stars == 1 ? "star" : "stars")}",
                    "done",
                    stars,
                    q.IsBoss,
                    $"/kids/quests/{q.Slug}/scene"));
            }
            else if (!nextAssigned && IsQuestUnlocked(q, progressByQuest, trialsByPlace))
            {
                nextAssigned = true;
                rows.Add(new QuestRowVm(
                    q.Id, q.Order, q.Slug, q.StoryTitle,
                    "Next",
                    "next",
                    0,
                    q.IsBoss,
                    $"/kids/quests/{q.Slug}/scene"));
            }
            else
            {
                rows.Add(new QuestRowVm(
                    q.Id, q.Order, q.Slug, q.StoryTitle,
                    "Locked",
                    "locked",
                    0,
                    q.IsBoss,
                    null));
            }
        }

        return rows;
    }

    private bool IsQuestUnlocked(
        QuestDefinition quest,
        IReadOnlyDictionary<int, QuestProgressRecord> progressByQuest,
        IReadOnlyDictionary<int, CourseTrialProgressRecord>? trialsByPlace = null)
    {
        if (quest.Order <= 1)
        {
            var place = catalog.GetPlaces().FirstOrDefault(p => p.Id == quest.PlaceId);
            if (place?.RequiredQuestId is int reqId &&
                !(progressByQuest.TryGetValue(reqId, out var req) && req.Stars >= 1))
                return false;
            if (place?.RequiredTrialPlaceId is int reqTrialPlaceId &&
                (trialsByPlace is null ||
                 !(trialsByPlace.TryGetValue(reqTrialPlaceId, out var trialRec) && trialRec.Passed)))
                return false;
            return true;
        }

        var prev = catalog.GetQuestsForPlace(quest.PlaceId)
            .FirstOrDefault(q => q.Order == quest.Order - 1);
        return prev is null ||
               (progressByQuest.TryGetValue(prev.Id, out var prevProg) && prevProg.Stars >= 1);
    }

    private static List<CompanionCardVm> BuildParty(
        IReadOnlyList<CompanionBio> companions,
        IReadOnlyDictionary<int, QuestProgressRecord> progressByQuest)
        => companions.Select(c =>
        {
            var unlocked = c.UnlockedAfterQuestId is null ||
                           (progressByQuest.TryGetValue(c.UnlockedAfterQuestId.Value, out var p) && p.Stars >= 1);
            return new CompanionCardVm(c.Key, c.Name, c.Role, c.JoinNote, unlocked);
        }).ToList();
}

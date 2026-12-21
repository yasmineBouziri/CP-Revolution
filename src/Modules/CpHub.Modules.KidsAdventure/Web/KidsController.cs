using CpHub.Contracts;
using CpHub.Modules.KidsAdventure.Application;
using CpHub.Modules.KidsAdventure.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CpHub.Modules.KidsAdventure.Web;

[Route("kids")]
public sealed class KidsController(
    IKidsAdventurePages adventure,
    ICurrentUser currentUser) : Controller
{
    private int ResolveUserId() => currentUser.UserId ?? 1;

    public override void OnActionExecuted(ActionExecutedContext context)
    {
        if (context.Result is ViewResult { Model: var model })
        {
            var status = model switch
            {
                WorldMapVm vm => vm.Status,
                IntroStoryVm vm => vm.Status,
                QuestSceneVm vm => vm.Status,
                ManuscriptPageVm vm => vm.Status,
                QuestPuzzleVm vm => vm.Status,
                QuestSpellVm vm => vm.Status,
                BackpackVm vm => vm.Status,
                VillageVm vm => vm.Status,
                TrainingHallVm vm => vm.Status,
                KidsCommunityVm vm => vm.Status,
                AskMentorVm vm => vm.Status,
                CourseTrialPageVm vm => vm.Status,
                CourseTransitionStoryVm vm => vm.Status,
                _ => null
            };
            if (status is not null)
            {
                HttpContext.Items["Kids:Stars"] = status.Stars;
                HttpContext.Items["Kids:Lives"] = status.Lives;
            }
        }
        base.OnActionExecuted(context);
    }

    [HttpGet("")]
    public async Task<IActionResult> World(string? place, CancellationToken ct)
        => View("World", await adventure.GetWorldMapAsync(ResolveUserId(), place, ct));

    [HttpGet("intro")]
    public async Task<IActionResult> Intro(CancellationToken ct)
        => View("Intro", await adventure.GetIntroAsync(ResolveUserId(), ct));

    [HttpPost("intro/complete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CompleteIntro(CancellationToken ct)
    {
        await adventure.MarkIntroSeenAsync(ResolveUserId(), ct);
        return RedirectToAction(nameof(World));
    }

    [HttpGet("quests/{slug}/scene")]
    public async Task<IActionResult> Scene(string slug, CancellationToken ct)
    {
        var result = await adventure.GetSceneAsync(ResolveUserId(), slug, ct);
        return result.IsFailure ? RedirectToAction(nameof(World)) : View("Scene", result.Value);
    }

    [HttpGet("quests/{slug}/manuscript")]
    public async Task<IActionResult> Manuscript(string slug, string? review = null, CancellationToken ct = default)
    {
        var result = await adventure.GetManuscriptAsync(ResolveUserId(), slug, review, ct);
        return result.IsFailure ? RedirectToAction(nameof(World)) : View("Manuscript", result.Value);
    }

    [HttpPost("quests/{slug}/note")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveNote(string slug, string? text, CancellationToken ct)
    {
        var result = await adventure.SaveNoteAsync(ResolveUserId(), slug, text ?? string.Empty, ct);
        if (result.IsFailure)
            return NotFound();

        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            return Json(new { saved = true, updatedAt = result.Value!.UpdatedAtUtc.ToString("HH:mm") });

        return RedirectToAction(nameof(Manuscript), new { slug });
    }

    [HttpGet("quests/{slug}/puzzle")]
    public async Task<IActionResult> Puzzle(string slug, CancellationToken ct)
    {
        var result = await adventure.GetPuzzleAsync(ResolveUserId(), slug, ct);
        return result.IsFailure ? RedirectToAction(nameof(World)) : View("Puzzle", result.Value);
    }

    [HttpPost("quests/{slug}/puzzle/check")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckPuzzle(string slug, int selectedIndex, int? questionIndex = null)
    {
        var (passed, message) = await adventure.CheckPuzzleAsync(slug, selectedIndex, questionIndex);
        return Json(new { passed, message });
    }

    [HttpGet("quests/{slug}/spell")]
    public async Task<IActionResult> Spell(string slug, bool retake = false, CancellationToken ct = default)
    {
        var result = await adventure.GetSpellAsync(ResolveUserId(), slug, retake, ct);
        return result.IsFailure ? RedirectToAction(nameof(World)) : View("Spell", result.Value);
    }

    [HttpPost("quests/{slug}/spell/run")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RunSpell(string slug, string? answerValue, string[]? blankValues, CancellationToken ct)
    {
        var combined = blankValues is { Length: > 0 }
            ? string.Join("||", blankValues.Select(v => v ?? string.Empty))
            : (answerValue ?? string.Empty);
        var result = await adventure.RunSpellAsync(ResolveUserId(), slug, combined, ct);
        if (result.IsFailure)
            return RedirectToAction(nameof(World));

        if (result.Value!.RedirectToManuscriptForReview)
            return RedirectToAction(nameof(Manuscript), new { slug, review = "lives" });

        return View("Spell", result.Value);
    }

    [HttpPost("quests/{slug}/spell/hint")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Hint(string slug, string tier, CancellationToken ct)
    {
        var result = await adventure.RevealHintAsync(ResolveUserId(), slug, tier, ct);
        return result.IsFailure ? RedirectToAction(nameof(World)) : View("Spell", result.Value);
    }

    [HttpPost("quests/{slug}/spell/riddle")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Riddle(string slug, int selectedIndex, CancellationToken ct)
    {
        var result = await adventure.SolveRiddleAsync(ResolveUserId(), slug, selectedIndex, ct);
        if (result.IsFailure)
        {
            return Request.Headers["X-Requested-With"] == "XMLHttpRequest"
                ? NotFound()
                : RedirectToAction(nameof(World));
        }

        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
        {
            var vm = result.Value!;
            return Json(new
            {
                correct = vm.RiddleCorrect,
                riddleSolved = vm.RiddleSolved,
                feedback = vm.RiddleFeedback,
                starsEarned = vm.StarsEarned,
                totalStars = vm.Status.Stars,
                lives = vm.Status.Lives,
                correctIndex = vm.Riddle.CorrectIndex,
                selectedIndex
            });
        }

        return View("Spell", result.Value);
    }

    [HttpGet("backpack")]
    public async Task<IActionResult> Backpack(CancellationToken ct)
        => View("Backpack", await adventure.GetBackpackAsync(ResolveUserId(), ct));

    [HttpGet("village")]
    public async Task<IActionResult> Village(CancellationToken ct)
        => View("Village", await adventure.GetVillageAsync(ResolveUserId(), ct));

    [HttpGet("training")]
    public async Task<IActionResult> Training(CancellationToken ct)
        => View("TrainingHall", await adventure.GetTrainingHallAsync(ResolveUserId(), null, ct));

    [HttpGet("training/{slug}")]
    public async Task<IActionResult> TrainingProblem(string slug, CancellationToken ct)
    {
        var vm = await adventure.GetTrainingHallAsync(ResolveUserId(), slug, ct);
        if (!vm.IsUnlocked || vm.SelectedLetter is null)
            return RedirectToAction(nameof(Training));
        return View("TrainingHall", vm);
    }

    [HttpPost("training/run")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RunTraining(
        string slug, string? sourceCode, string? customInput, CancellationToken ct)
    {
        var outcome = await adventure.RunTrainingAsync(
            ResolveUserId(), slug, sourceCode ?? string.Empty, customInput ?? string.Empty, ct);
        return BuildRunOutcomeJson(outcome);
    }

    [HttpPost("training/submit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitTraining(string slug, string? sourceCode, CancellationToken ct)
    {
        var userId = ResolveUserId();
        var outcome = await adventure.SubmitTrainingAsync(userId, slug, sourceCode ?? string.Empty, ct);
        var hall = await adventure.GetTrainingHallAsync(userId, slug, ct);
        return BuildRunOutcomeJson(outcome, hall.Status.HopeLight, hall.Status.HopeLightGoal);
    }

    [HttpGet("community")]
    public async Task<IActionResult> Community(string? category = null, bool posted = false, CancellationToken ct = default)
        => View("Community", await adventure.GetCommunityAsync(ResolveUserId(), category, posted, ct));

    [HttpPost("community")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PostCommunity(
        string? category, string? title, string? body, string? codeSnippet, CancellationToken ct)
    {
        await adventure.CreateCommunityPostAsync(
            ResolveUserId(),
            category ?? "Help with a lesson",
            title ?? string.Empty,
            body ?? string.Empty,
            codeSnippet,
            ct);
        return RedirectToAction(nameof(Community), new { posted = true });
    }

    [HttpGet("ask-mentor")]
    public async Task<IActionResult> AskMentor(bool posted = false, CancellationToken ct = default)
        => View("AskMentor", await adventure.GetAskMentorAsync(ResolveUserId(), posted: posted, ct: ct));

    [HttpPost("ask-mentor")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PostMentorQuestion(string? questSlug, string? question, CancellationToken ct)
    {
        await adventure.SubmitMentorQuestionAsync(ResolveUserId(), questSlug, question, ct);
        return RedirectToAction(nameof(AskMentor), new { posted = true });
    }

    [HttpGet("courses/{placeSlug}/trial")]
    public async Task<IActionResult> CourseTrial(string placeSlug, bool retake = false, CancellationToken ct = default)
    {
        var result = await adventure.GetCourseTrialAsync(ResolveUserId(), placeSlug, retake, ct);
        return result.IsFailure ? RedirectToAction(nameof(World)) : View("CourseTrial", result.Value);
    }

    [HttpPost("courses/{placeSlug}/trial/run")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RunCourseTrialCode(
        string placeSlug, string? variantId, string? itemId, string? sourceCode, string? customInput, CancellationToken ct = default)
    {
        var outcome = await adventure.RunCourseTrialProblemAsync(
            ResolveUserId(),
            placeSlug,
            variantId ?? string.Empty,
            itemId ?? string.Empty,
            sourceCode ?? string.Empty,
            customInput ?? string.Empty,
            ct);
        return BuildRunOutcomeJson(outcome);
    }

    private JsonResult BuildRunOutcomeJson(TrainingRunOutcome outcome, int? hopeLight = null, int? hopeLightGoal = null)
        => Json(new
        {
            passed = outcome.Passed,
            usedLiveJudge = outcome.UsedLiveJudge,
            output = outcome.Output,
            title = outcome.FeedbackTitle,
            body = outcome.FeedbackBody,
            hopeLight,
            hopeLightGoal,
            tests = (outcome.Tests ?? Array.Empty<TestResult>()).Select(t => new
            {
                name = t.Name,
                verdict = t.Verdict.ToString(),
                timeMs = t.TimeMs,
                hidden = t.Hidden
            })
        });

    [HttpPost("courses/{placeSlug}/trial/submit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitCourseTrial(
        string placeSlug,
        string? variantId,
        Dictionary<string, string>? quizAnswers,
        Dictionary<string, string[]>? blankAnswers,
        Dictionary<string, string>? codeAnswers,
        CancellationToken ct = default)
    {
        var result = await adventure.SubmitCourseTrialAsync(
            ResolveUserId(),
            placeSlug,
            variantId,
            quizAnswers ?? new Dictionary<string, string>(),
            blankAnswers ?? new Dictionary<string, string[]>(),
            codeAnswers ?? new Dictionary<string, string>(),
            ct);

        if (result.IsFailure)
            return RedirectToAction(nameof(World));

        return View("CourseTrial", result.Value);
    }

    [HttpGet("courses/{placeSlug}/story")]
    public async Task<IActionResult> CourseStory(string placeSlug, bool unlocked = false, CancellationToken ct = default)
    {
        var result = await adventure.GetCourseTransitionStoryAsync(ResolveUserId(), placeSlug, unlocked, ct);
        return result.IsFailure ? RedirectToAction(nameof(World)) : View("CourseStory", result.Value);
    }
}

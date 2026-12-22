using CpHub.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CpHub.Modules.Community.Web;

/// <summary>Feed, post page, composer and post actions. Kids are sent to the kids corner.</summary>
public sealed class CommunityController(ICommunityPages pages) : Controller
{
    private const string FlashKey = "CommunityMessage";
    private const string FlashErrorKey = "CommunityError";

    [HttpGet("community")]
    public async Task<IActionResult> Index(string? category, string? view, string? q, string? tag, int page = 1, CancellationToken ct = default)
    {
        if (pages.IsKid)
            return RedirectToAction(nameof(KidsCornerController.Index), "KidsCorner");
        return View(await pages.FeedAsync(category, view == "saved", q, tag, page, TempData[FlashKey] as string, ct));
    }

    [HttpGet("community/post/{id}")]
    public async Task<IActionResult> Post(string id, CancellationToken ct)
    {
        var error = TempData[FlashErrorKey] as string;
        var vm = await pages.PostAsync(id, error ?? TempData[FlashKey] as string, error is not null, ct);
        return vm is null ? NotFound() : View(vm);
    }

    [HttpGet("community/compose")]
    public IActionResult Compose(PostKind kind = PostKind.Question, int? lessonId = null, string? category = null)
    {
        if (pages.IsKid)
            return StatusCode(StatusCodes.Status403Forbidden);
        if (kind == PostKind.Resource)
            return Redirect("/resources/upload"); // resources are owned by the Resources module
        return View(pages.NewCompose(kind, lessonId, category));
    }

    [HttpPost("community/compose")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Compose(ComposeInput input, CancellationToken ct)
    {
        if (pages.IsKid)
            return StatusCode(StatusCodes.Status403Forbidden);
        var (postId, form) = await pages.ComposeAsync(input, ct);
        if (postId is null)
            return View(form);
        TempData[FlashKey] = "Posted.";
        return RedirectToAction(nameof(Post), new { id = postId });
    }

    [HttpPost("community/post/{id}/answer")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Answer(string id, string? body, string? code, string? language, CancellationToken ct)
        => Back(id, await pages.AnswerAsync(id, body, code, language, ct), "Answer posted.");

    [HttpPost("community/post/{id}/comment")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Comment(string id, string? answerId, string? text, CancellationToken ct)
        => Back(id, await pages.CommentAsync(id, answerId, text, ct));

    [HttpPost("community/post/{id}/helpful")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Helpful(string id, string? answerId, string? returnUrl, CancellationToken ct)
    {
        var r = await pages.ToggleHelpfulAsync(id, answerId, ct);
        if (r.IsFailure)
            TempData[FlashErrorKey] = r.Error.Message;
        return LocalOrPost(returnUrl, id);
    }

    [HttpPost("community/post/{id}/accept/{answerId}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Accept(string id, string answerId, CancellationToken ct)
        => Back(id, await pages.AcceptAsync(id, answerId, ct), "Answer accepted and pinned.");

    [HttpPost("community/post/{id}/save")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(string id, string? returnUrl, CancellationToken ct)
    {
        var r = await pages.ToggleSaveAsync(id, ct);
        if (r.IsFailure)
            TempData[FlashErrorKey] = r.Error.Message;
        return LocalOrPost(returnUrl, id);
    }

    [HttpPost("community/post/{id}/kids")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Kids(string id, bool visible, CancellationToken ct)
        => Back(id, await pages.SetKidsVisibleAsync(id, visible, ct), visible ? "Kids can now read this post." : "Hidden from kids.");

    [HttpPost("community/post/{id}/report")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Report(string id, string? answerId, string? reason, CancellationToken ct)
        => Back(id, await pages.ReportAsync(id, answerId, reason, ct), "Thanks, a moderator will look at it.");

    [HttpPost("community/post/{id}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        var r = await pages.DeleteAsync(id, ct);
        if (r.IsFailure)
            return Back(id, r);
        TempData[FlashKey] = "Post removed.";
        return RedirectToAction(nameof(Index));
    }

    private IActionResult Back(string id, CpHub.SharedKernel.Result r, string? success = null)
    {
        if (r.IsFailure)
            TempData[FlashErrorKey] = r.Error.Message;
        else if (success is not null)
            TempData[FlashKey] = success;
        return RedirectToAction(nameof(Post), new { id });
    }

    private IActionResult LocalOrPost(string? returnUrl, string id)
        => Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction(nameof(Post), new { id });
}

/// <summary>Kids corner (read-only kids-visible posts, ask a mentor) and the mentor queue.</summary>
public sealed class KidsCornerController(ICommunityPages pages) : Controller
{
    [HttpGet("community/kids-corner")]
    public async Task<IActionResult> Index(bool asked = false, CancellationToken ct = default)
        => View(await pages.KidsCornerAsync(asked, ct));

    [HttpPost("community/kids-corner/ask")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ask(string? text, string? context, CancellationToken ct)
    {
        var r = await pages.AskMentorAsync(text, context, ct);
        if (r.IsFailure)
            TempData["CommunityError"] = r.Error.Message;
        return RedirectToAction(nameof(Index), new { asked = r.IsSuccess });
    }

    [HttpGet("mentor/queue")]
    public async Task<IActionResult> Queue(bool answered = false, CancellationToken ct = default)
        => pages.IsMentor ? View(await pages.MentorQueueAsync(answered, ct)) : StatusCode(StatusCodes.Status403Forbidden);

    [HttpPost("mentor/queue/{id}/reply")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reply(string id, string? text, CancellationToken ct)
    {
        if (!pages.IsMentor)
            return StatusCode(StatusCodes.Status403Forbidden);
        var r = await pages.ReplyToKidAsync(id, text, ct);
        TempData["CommunityError"] = r.IsFailure ? r.Error.Message : null;
        return RedirectToAction(nameof(Queue));
    }
}

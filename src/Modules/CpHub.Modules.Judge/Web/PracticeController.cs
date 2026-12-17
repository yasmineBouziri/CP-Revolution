using CpHub.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace CpHub.Modules.Judge.Web;

/// <summary>
/// The "C" of MVC for the Judge: /practice, /practice/{slug}, /submissions.
/// A controller only reads the request, calls the Judge's use cases through <see cref="IJudgePages"/>,
/// and hands the resulting ViewModel to a view (spec 3.3, thin controllers).
/// </summary>
public sealed class PracticeController(IJudgePages judge, ICurrentUser currentUser) : Controller
{
    // GET /practice : the problem list
    [HttpGet("practice")]
    public async Task<IActionResult> Index(string? q, int? difficulty, CancellationToken ct)
        => View(await judge.ListAsync(q, difficulty, currentUser.UserId, ct));

    // GET /practice/{slug} : statement, editor, verdicts
    [HttpGet("practice/{slug}")]
    public async Task<IActionResult> Details(string slug, string? tab, int? submissionId, CancellationToken ct)
    {
        var page = await judge.ProblemAsync(slug, currentUser.UserId, tab, submissionId, ct);
        return page.IsFailure ? NotFound() : View(page.Value);
    }

    // POST /practice/{slug}/run : run on custom input (called by practice.js, answers JSON)
    [HttpPost("practice/{slug}/run")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Run(string slug, string? sourceCode, string? customInput, CancellationToken ct)
    {
        sourceCode ??= string.Empty;
        customInput ??= string.Empty;

        var run = await judge.RunAsync(slug, sourceCode, customInput, ct);
        if (run is null)
            return NotFound();

        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
        {
            return Json(new
            {
                verdict = run.Verdict.ToString(),
                output = run.Output,
                compileLog = run.CompileLog,
                timeMs = run.TimeMs
            });
        }

        // No JavaScript: show the same page again with the run result inside it.
        var page = await judge.ProblemAfterRunAsync(slug, currentUser.UserId, sourceCode, customInput, run, ct);
        return page.IsFailure ? NotFound() : View("Details", page.Value);
    }

    // POST /practice/{slug}/submit : judge against all tests, then show the verdicts
    [HttpPost("practice/{slug}/submit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(string slug, string? sourceCode, CancellationToken ct)
    {
        if (currentUser.UserId is not int userId)
            return Unauthorized();

        var submit = await judge.SubmitAsync(slug, userId, sourceCode ?? string.Empty, ct);
        if (submit.IsFailure)
            return submit.Error.Code == "Judge.ProblemNotFound" ? NotFound() : BadRequest(submit.Error.Message);

        return RedirectToAction(nameof(Details), new { slug, submissionId = submit.Value });
    }

    // GET /submissions : my history
    [HttpGet("submissions")]
    public async Task<IActionResult> Submissions(CancellationToken ct)
    {
        if (currentUser.UserId is not int userId)
            return Unauthorized();

        return View(await judge.SubmissionsAsync(userId, ct));
    }
}

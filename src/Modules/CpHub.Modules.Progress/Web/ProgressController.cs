using CpHub.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CpHub.Modules.Progress.Web;

/// <summary>/progress/accounts: link, verify, sync and unlink the Codeforces handle; shows my progress.</summary>
public sealed class ProgressController(IProgressPages pages, ICurrentUser currentUser) : Controller
{
    [HttpGet("progress/accounts")]
    public async Task<IActionResult> Accounts(CancellationToken ct)
    {
        if (currentUser.UserId is not int userId || currentUser.IsKid)
            return StatusCode(StatusCodes.Status403Forbidden);
        return View(await pages.AccountsPageAsync(userId, TempData["Message"] as string, TempData["IsError"] is true, ct));
    }

    [HttpPost("progress/accounts/link")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Link(string? handle, CancellationToken ct)
        => Act(async uid => await pages.LinkAsync(uid, handle ?? string.Empty, ct), "Handle saved. Put the code in your Codeforces profile, then press Verify.");

    [HttpPost("progress/accounts/verify")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Verify(CancellationToken ct)
        => Act(async uid => await pages.VerifyAsync(uid, ct), "Verified! Your Codeforces submissions are now counted.");

    [HttpPost("progress/accounts/sync")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Sync(CancellationToken ct)
        => Act(async uid => { var n = await pages.SyncNowAsync(uid, ct); return SharedKernel.Result.Success(); }, "Sync finished.");

    [HttpPost("progress/accounts/unlink")]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Unlink(CancellationToken ct)
        => Act(async uid => { await pages.UnlinkAsync(uid, ct); return SharedKernel.Result.Success(); }, "Handle removed. Your past activity is kept.");

    private async Task<IActionResult> Act(Func<int, Task<SharedKernel.Result>> action, string successMessage)
    {
        if (currentUser.UserId is not int userId || currentUser.IsKid)
            return StatusCode(StatusCodes.Status403Forbidden);
        var result = await action(userId);
        TempData["Message"] = result.IsSuccess ? successMessage : result.Error.Message;
        TempData["IsError"] = result.IsFailure;
        return RedirectToAction(nameof(Accounts));
    }
}

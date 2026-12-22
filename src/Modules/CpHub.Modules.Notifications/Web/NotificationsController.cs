using CpHub.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace CpHub.Modules.Notifications.Web;

/// <summary>/notifications and /settings/notifications. Thin: request in, one facade call, ViewModel out.</summary>
public sealed class NotificationsController(INotificationPages pages, ICurrentUser currentUser) : Controller
{
    [HttpGet("notifications")]
    public async Task<IActionResult> Index(CancellationToken ct)
        => currentUser.UserId is int userId ? View(await pages.InboxAsync(userId, ct)) : Unauthorized();

    // Polled by the bell (spec: "refreshed periodically"); answers JSON.
    [HttpGet("notifications/unread-count")]
    public async Task<IActionResult> UnreadCount(CancellationToken ct)
        => currentUser.UserId is int userId ? Json(new { unread = await pages.UnreadCountAsync(userId, ct) }) : Unauthorized();

    [HttpPost("notifications/{id}/read")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(string id, string? returnUrl, CancellationToken ct)
    {
        if (currentUser.UserId is not int userId)
            return Unauthorized();
        var result = await pages.MarkReadAsync(userId, id, ct);
        if (result.IsFailure)
            return NotFound();
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction(nameof(Index));
    }

    [HttpPost("notifications/read-all")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        if (currentUser.UserId is not int userId)
            return Unauthorized();
        await pages.MarkReadAsync(userId, null, ct);
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("settings/notifications")]
    public async Task<IActionResult> Settings(CancellationToken ct)
        => currentUser.UserId is int userId ? View(await pages.SettingsAsync(userId, ct)) : Unauthorized();

    [HttpPost("settings/notifications")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Settings(string[]? inApp, string[]? email, CancellationToken ct)
    {
        if (currentUser.UserId is not int userId)
            return Unauthorized();
        await pages.SaveSettingsAsync(userId, inApp ?? [], email ?? [], ct);
        TempData["Saved"] = true;
        return RedirectToAction(nameof(Settings));
    }
}

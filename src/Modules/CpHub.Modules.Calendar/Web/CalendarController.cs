using CpHub.Contracts;
using CpHub.Modules.Calendar.Web.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CpHub.Modules.Calendar.Web;

/// <summary>/calendar, /calendar/day/{date}, /calendar/event/{id}, follow, Going, and new events for admins/organizers.</summary>
public sealed class CalendarController(ICalendarPages pages, ICurrentUser currentUser) : Controller
{
    private bool IsAdmin => currentUser.IsInRole(Roles.Admin);
    private bool CanCreate => IsAdmin || currentUser.IsInRole(Roles.Organizer);

    [HttpGet("calendar")]
    public async Task<IActionResult> Index(int? year, int? month, string? tab, DateOnly? date, [FromQuery(Name = "src")] int[]? src, CancellationToken ct)
    {
        var parsedTab = Enum.TryParse<CalendarTab>(tab, ignoreCase: true, out var t) ? t : CalendarTab.All;
        return View(await pages.MonthAsync(currentUser.UserId, year, month, parsedTab, date, src ?? [], CanCreate, ct));
    }

    [HttpGet("calendar/day/{date}")]
    public IActionResult Day(DateOnly date) => Redirect($"/calendar?year={date.Year}&month={date.Month}&date={date:yyyy-MM-dd}");

    [HttpGet("calendar/event/{id:int}")]
    public async Task<IActionResult> Event(int id, CancellationToken ct)
    {
        var page = await pages.EventAsync(id, currentUser.UserId, IsAdmin, ct);
        return page.IsFailure ? NotFound() : View(page.Value);
    }

    [HttpPost("calendar/event/{id:int}/register")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(int id, string[]? reminders, CancellationToken ct)
    {
        if (currentUser.UserId is not int userId)
            return Unauthorized();
        var result = await pages.RegisterAsync(userId, id, reminders ?? [], ct);
        if (result.IsFailure)
            TempData["Error"] = result.Error.Message;
        return RedirectToAction(nameof(Event), new { id });
    }

    [HttpPost("calendar/event/{id:int}/unregister")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Unregister(int id, CancellationToken ct)
    {
        if (currentUser.UserId is not int userId)
            return Unauthorized();
        await pages.UnregisterAsync(userId, id, ct);
        return RedirectToAction(nameof(Event), new { id });
    }

    [HttpPost("calendar/sources/{id:int}/follow")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Follow(int id, string? returnUrl, CancellationToken ct)
    {
        if (currentUser.UserId is not int userId)
            return Unauthorized();
        var result = await pages.ToggleFollowAsync(userId, id, ct);
        if (result.IsFailure)
            return NotFound();
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction(nameof(Index));
    }

    [HttpGet("calendar/events/new")]
    public async Task<IActionResult> New(CancellationToken ct)
        => CanCreate ? View(await pages.NewEventFormAsync(IsAdmin, ct)) : StatusCode(StatusCodes.Status403Forbidden);

    [HttpPost("calendar/events/new")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> New(EventFormInput input, CancellationToken ct)
    {
        if (!CanCreate || currentUser.UserId is not int userId)
            return StatusCode(StatusCodes.Status403Forbidden);
        var result = await pages.CreateEventAsync(userId, IsAdmin, input, ct);
        if (result.IsFailure)
            return View(await pages.InvalidFormAsync(input, IsAdmin, result.Error.Message.Split('\n'), ct));
        TempData["Error"] = IsAdmin ? null : "Submitted. An admin will review your event before it appears.";
        return RedirectToAction(nameof(Event), new { id = result.Value });
    }
}

/// <summary>Widget NextContestCard (spec 5.6). Markup in Themes/*/Views/Shared/Components/NextContestCard.</summary>
public sealed class NextContestCardViewComponent(ICalendarPages pages) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(NextContestArgs args)
    {
        var vm = await pages.NextContestAsync(args.UserId);
        return vm is null ? Content(string.Empty) : View(vm);
    }
}

/// <summary>What the widget provider hands to the ViewComponent.</summary>
public sealed record NextContestArgs(int? UserId);

internal sealed class NextContestWidget(string slot, int order) : IWidgetProvider
{
    public string Slot => slot;
    public string ViewComponent => "NextContestCard";
    public int Order => order;
    public object? Model(WidgetContext ctx) => ctx.IsKid ? null : new NextContestArgs(ctx.UserId);
}

using Microsoft.AspNetCore.Mvc;

namespace CpHub.Modules.Search.Web;

public sealed class SearchController(ISearchPages pages) : Controller
{
    [HttpGet("/search")]
    public async Task<IActionResult> Index([FromQuery] string? q, CancellationToken ct)
    {
        var vm = await pages.SearchAsync(q, ct);
        return View(vm);
    }
}

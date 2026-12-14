using Microsoft.AspNetCore.Mvc;

namespace CpHub.Web.Controllers;

/// <summary>
/// Development-only style guide rendering every theme component in every state (spec section 5.9).
/// </summary>
[Route("dev/styleguide")]
public sealed class StyleGuideController(IWebHostEnvironment env) : Controller
{
    [HttpGet("")]
    public IActionResult Index()
    {
        if (!env.IsDevelopment())
            return NotFound();

        return View();
    }
}

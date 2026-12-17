using Microsoft.AspNetCore.Mvc;

namespace CpHub.Modules.Judge.Web;

/// <summary>
/// Small reusable editor for one problem, so other pages (for example a lesson's practice section)
/// can embed it with: @await Component.InvokeAsync("JudgePanel", new { problemId = 5 })
/// </summary>
public sealed class JudgePanelViewComponent(IJudgePages judge) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(int problemId)
    {
        var panel = await judge.PanelAsync(problemId, HttpContext.RequestAborted);
        return panel is null ? Content(string.Empty) : View(panel);
    }
}

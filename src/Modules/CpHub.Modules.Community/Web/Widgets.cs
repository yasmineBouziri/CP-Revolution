using CpHub.Contracts;
using CpHub.Modules.Community.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace CpHub.Modules.Community.Web;

/// <summary>What the Trending provider hands to its ViewComponent.</summary>
public sealed record TrendingArgs(int? UserId);

/// <summary>Widget Trending (community.side): most used tags of the last two weeks.</summary>
public sealed class TrendingViewComponent(ICommunityPages pages) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(TrendingArgs args)
    {
        var vm = await pages.TrendingAsync();
        return vm.Tags.Count == 0 ? Content(string.Empty) : View(vm);
    }
}

/// <summary>Widget AskQuestion (lesson.margin): opens the composer tagged to the lesson.</summary>
public sealed class AskQuestionViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(AskQuestionVm model) => View(model);
}

internal sealed class TrendingWidget : IWidgetProvider
{
    public string Slot => WidgetSlots.CommunitySide;
    public string ViewComponent => "Trending";
    public int Order => 20;
    public object? Model(WidgetContext ctx) => ctx.IsKid ? null : new TrendingArgs(ctx.UserId);
}

internal sealed class AskQuestionWidget : IWidgetProvider
{
    public string Slot => WidgetSlots.LessonMargin;
    public string ViewComponent => "AskQuestion";
    public int Order => 20;

    public object? Model(WidgetContext ctx)
    {
        if (ctx.IsKid || ctx.UserId is null)
            return null;
        int? lessonId = ctx.Args is not null && ctx.Args.TryGetValue("lessonId", out var raw) && int.TryParse(raw, out var id) ? id : null;
        return new AskQuestionVm(lessonId, lessonId is int l ? $"/community/compose?kind=Question&lessonId={l}&category=learning" : "/community/compose?kind=Question");
    }
}

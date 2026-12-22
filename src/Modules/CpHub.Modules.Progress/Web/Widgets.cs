using CpHub.Contracts;
using CpHub.Modules.Progress.Application;
using CpHub.Modules.Progress.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace CpHub.Modules.Progress.Web;

// Widget providers (spec 5.6). WidgetContext.Model is synchronous, so a provider only says WHOSE progress to show;
// the ViewComponent loads the data asynchronously. A profile page may pass Args["userId"] to show someone else.

internal abstract class ProgressWidget(string slot, string viewComponent, int order) : IWidgetProvider
{
    public string Slot => slot;
    public string ViewComponent => viewComponent;
    public int Order => order;

    public object? Model(WidgetContext ctx)
    {
        if (ctx.IsKid)
            return null; // kids have their own stars and lives, not this
        var owner = ctx.Args is not null && ctx.Args.TryGetValue("userId", out var raw) && int.TryParse(raw, out var id) ? id : ctx.UserId;
        return owner is int userId ? new ProgressWidgetArgs(userId, userId == ctx.UserId) : null;
    }
}

internal sealed class LinkedAccountsWidget() : ProgressWidget(WidgetSlots.ProfileSide, "LinkedAccounts", 10);
internal sealed class BadgesWidget() : ProgressWidget(WidgetSlots.ProfileSide, "BadgeChips", 20);
internal sealed class TilesWidget() : ProgressWidget(WidgetSlots.ProfileMain, "ProgressTiles", 10);
internal sealed class HeatmapWidget() : ProgressWidget(WidgetSlots.ProfileMain, "Heatmap", 20);

internal sealed class WeeklyRankingWidget : IWidgetProvider
{
    public string Slot => WidgetSlots.CommunitySide;
    public string ViewComponent => "WeeklyRanking";
    public int Order => 40;
    public object? Model(WidgetContext ctx) => ctx.IsKid ? null : new ProgressWidgetArgs(ctx.UserId ?? 0, false);
}

// ViewComponents: public (MVC discovers them), they only build a ViewModel; markup is in the theme.

public sealed class LinkedAccountsViewComponent(IProgressPages pages) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(ProgressWidgetArgs args) => View(await pages.AccountsAsync(args.UserId, args.IsOwner));
}

public sealed class BadgeChipsViewComponent(IProgressPages pages) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(ProgressWidgetArgs args) => View(await pages.BadgesAsync(args.UserId));
}

public sealed class ProgressTilesViewComponent(IProgressPages pages) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(ProgressWidgetArgs args) => View(await pages.TilesAsync(args.UserId));
}

public sealed class HeatmapViewComponent(IProgressPages pages) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(ProgressWidgetArgs args) => View(await pages.HeatmapAsync(args.UserId));
}

public sealed class WeeklyRankingViewComponent(IProgressPages pages) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(ProgressWidgetArgs args)
        => View(await pages.WeeklyRankingAsync(args.UserId == 0 ? null : args.UserId));
}

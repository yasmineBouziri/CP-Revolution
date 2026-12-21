using CpHub.Contracts;
using CpHub.UiKit.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace CpHub.UiKit.Components;

public static class NavigationCatalog
{
    private static readonly Dictionary<string, (string Label, string Url)> Targets = new(StringComparer.OrdinalIgnoreCase)
    {
        ["learn"] = ("Learn", "/learn"),
        ["practice"] = ("Practice", "/practice"),
        ["community"] = ("Community", "/community"),
        ["calendar"] = ("Calendar", "/calendar"),
        ["mentor-queue"] = ("Mentor queue", "/mentor/queue"),
        ["admin"] = ("Admin", "/admin"),
        ["kids.adventure"] = ("My adventure", "/kids"),
        ["kids.training"] = ("Training hall", "/kids/training"),
        ["kids.backpack"] = ("Backpack", "/kids/backpack"),
        ["kids.community"] = ("Community", "/kids/community"),
        ["kids.ask-mentor"] = ("Ask a mentor", "/kids/ask-mentor")
    };

    public static IReadOnlyList<NavItemVm> ResolveForRole(IConfiguration config, string role, string currentPath)
    {
        var keys = config.GetSection($"Navigation:{role}").Get<string[]>()
                   ?? config.GetSection("Navigation:Member").Get<string[]>()
                   ?? ["learn", "practice", "community", "calendar"];

        var list = new List<NavItemVm>(keys.Length);
        foreach (var key in keys)
        {
            if (!Targets.TryGetValue(key, out var target))
                continue;

            var isActive = IsTargetActive(key, target.Url, currentPath);

            list.Add(new NavItemVm(key, target.Label, target.Url, isActive));
        }

        return list;
    }

    private static bool IsTargetActive(string key, string targetUrl, string currentPath)
    {
        if (string.IsNullOrEmpty(currentPath))
            return false;

        if (string.Equals(key, "kids.adventure", StringComparison.OrdinalIgnoreCase))
        {
            return string.Equals(currentPath, "/kids", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(currentPath, "/kids/", StringComparison.OrdinalIgnoreCase) ||
                   currentPath.StartsWith("/kids/intro", StringComparison.OrdinalIgnoreCase) ||
                   currentPath.StartsWith("/kids/quests", StringComparison.OrdinalIgnoreCase) ||
                   currentPath.StartsWith("/kids/village", StringComparison.OrdinalIgnoreCase);
        }

        return string.Equals(currentPath, targetUrl, StringComparison.OrdinalIgnoreCase) ||
               currentPath.StartsWith(targetUrl + "/", StringComparison.OrdinalIgnoreCase);
    }
}

public sealed class NavBarViewComponent(
    IConfiguration config,
    ICurrentUser currentUser,
    IServiceProvider services) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var role = currentUser.IsInRole(Roles.Admin) ? Roles.Admin
            : currentUser.IsInRole(Roles.Mentor) ? Roles.Mentor
            : Roles.Member;

        var path = HttpContext.Request.Path.Value ?? "/";
        var query = HttpContext.Request.Query["q"].ToString();
        var items = NavigationCatalog.ResolveForRole(config, role, path);

        var displayName = "Member";
        var initials = "CP";
        var level = currentUser.Level ?? LevelKey.Beginner;
        var stage = 1;

        if (currentUser.UserId is int uid &&
            services.GetService(typeof(IUserDirectory)) is IUserDirectory directory)
        {
            var summary = await directory.GetAsync(uid);
            if (summary is not null)
            {
                displayName = summary.DisplayName;
                initials = summary.Initials;
                level = summary.Level ?? level;
                stage = summary.Stage;
            }
        }

        var profile = new ProfileMenuVm(displayName, initials, "CP Hub", level, stage, 0);
        var vm = new NavBarVm(items, query, new StreakChipVm(0), new XpChipVm(0), new BellVm(0), profile);
        return View(vm);
    }
}

public sealed class KidsNavBarViewComponent(
    IConfiguration config,
    ICurrentUser currentUser,
    IServiceProvider services) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var path = HttpContext.Request.Path.Value ?? "/";
        var items = NavigationCatalog.ResolveForRole(config, Roles.Kid, path);

        var initials = "KD";
        if (currentUser.UserId is int uid &&
            services.GetService(typeof(IUserDirectory)) is IUserDirectory directory)
        {
            var summary = await directory.GetAsync(uid);
            if (summary is not null)
                initials = summary.Initials;
        }

        var stars = HttpContext.Items["Kids:Stars"] as int? ?? 0;
        var lives = HttpContext.Items["Kids:Lives"] as int? ?? 3;

        return View(new KidsNavBarVm(items, Stars: stars, Lives: lives, initials));
    }
}

public sealed class ProfileMenuViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(ProfileMenuVm model) => View(model);
}

public sealed class LevelBadgeViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(LevelBadgeVm model) => View(model);
}

public sealed class LevelAvatarViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(LevelAvatarVm model) => View(model);
}

public sealed class StreakChipViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(StreakChipVm model) => View(model);
}

public sealed class XpChipViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(XpChipVm model) => View(model);
}

public sealed class NotificationBellViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(BellVm model) => View(model);
}

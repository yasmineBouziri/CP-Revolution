using CpHub.Contracts;
using Microsoft.AspNetCore.Mvc.Razor;

namespace CpHub.Web.Theming;

// Makes Razor look for views in Themes/<name>/Views first.
public class ThemeViewLocationExpander(string theme) : IViewLocationExpander
{
    public void PopulateValues(ViewLocationExpanderContext context)
        => context.Values["theme"] = theme;

    // {0} = view name, {1} = controller
    public IEnumerable<string> ExpandViewLocations(
        ViewLocationExpanderContext context, IEnumerable<string> defaultLocations) =>
        new[]
        {
            $"/Themes/{theme}/Views/{{1}}/{{0}}.cshtml",
            $"/Themes/{theme}/Views/Shared/{{0}}.cshtml"
        }.Concat(defaultLocations);
}

// One decision, one place: which layout does this user get?
public interface ILayoutSelector { string Layout { get; } }

public class LayoutSelector(ICurrentUser user) : ILayoutSelector
{
    public string Layout => user.IsKid ? "_KidsLayout" : "_Layout";
}
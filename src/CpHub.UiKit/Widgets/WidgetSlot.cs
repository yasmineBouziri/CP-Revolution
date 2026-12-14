using CpHub.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Logging;

namespace CpHub.UiKit.Widgets;

/// <summary>
/// Renders all registered <see cref="IWidgetProvider"/>s for a given slot, logging and skipping failures (spec 5.6).
/// </summary>
public sealed class WidgetSlotViewComponent(
    IEnumerable<IWidgetProvider> providers,
    ICurrentUser currentUser,
    ILogger<WidgetSlotViewComponent> logger) : ViewComponent
{
    public IViewComponentResult Invoke(string name, IReadOnlyDictionary<string, string>? args = null)
    {
        var context = new WidgetContext(currentUser.UserId, currentUser.IsKid, args);
        var entries = new List<(string ViewComponent, object Model)>();

        foreach (var provider in providers.Where(p => string.Equals(p.Slot, name, StringComparison.OrdinalIgnoreCase)).OrderBy(p => p.Order))
        {
            try
            {
                var model = provider.Model(context);
                if (model is not null)
                    entries.Add((provider.ViewComponent, model));
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Widget provider {ViewComponent} failed for slot {Slot}", provider.ViewComponent, name);
            }
        }

        return View(entries);
    }
}

/// <summary>
/// Enables &lt;widget-slot name="learn.side" /&gt; syntax in theme views (spec 5.6).
/// </summary>
[HtmlTargetElement("widget-slot", Attributes = "name")]
public sealed class WidgetSlotTagHelper(IViewComponentHelper viewComponentHelper) : TagHelper
{
    [HtmlAttributeName("name")]
    public string Name { get; set; } = string.Empty;

    [Microsoft.AspNetCore.Mvc.ViewFeatures.ViewContext]
    [HtmlAttributeNotBound]
    public Microsoft.AspNetCore.Mvc.Rendering.ViewContext ViewContext { get; set; } = default!;

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ((Microsoft.AspNetCore.Mvc.ViewFeatures.IViewContextAware)viewComponentHelper).Contextualize(ViewContext);
        var content = await viewComponentHelper.InvokeAsync("WidgetSlot", new { name = Name });
        output.TagName = null;
        output.Content.SetHtmlContent(content);
    }
}

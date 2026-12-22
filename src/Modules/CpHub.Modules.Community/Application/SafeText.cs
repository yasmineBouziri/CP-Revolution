using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace CpHub.Modules.Community.Application;

/// <summary>
/// Turns post text into safe HTML: everything is encoded first, then only paragraphs, line breaks, `inline code`
/// and **bold** are added back. No raw HTML from users ever reaches the page. (Markdig with a sanitiser, as the
/// spec suggests, can replace this once the package is added to Directory.Packages.props.)
/// </summary>
internal static partial class SafeText
{
    public static string ToHtml(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var sb = new StringBuilder();
        foreach (var paragraph in Paragraphs().Split(text.Replace("\r\n", "\n").Trim()))
        {
            var html = WebUtility.HtmlEncode(paragraph.Trim());
            html = InlineCode().Replace(html, "<code>$1</code>");
            html = Bold().Replace(html, "<strong>$1</strong>");
            sb.Append("<p>").Append(html.Replace("\n", "<br />")).Append("</p>");
        }
        return sb.ToString();
    }

    public static string Snippet(string? text, int max = 160)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;
        var flat = Whitespace().Replace(text, " ").Trim();
        return flat.Length <= max ? flat : flat[..max].TrimEnd() + "...";
    }

    public static string RelativeAge(DateTime thenUtc, DateTime nowUtc)
    {
        var d = nowUtc - thenUtc;
        if (d < TimeSpan.FromMinutes(1)) return "just now";
        if (d < TimeSpan.FromHours(1)) return $"{(int)d.TotalMinutes} min ago";
        if (d < TimeSpan.FromDays(1)) return $"{(int)d.TotalHours} h ago";
        if (d < TimeSpan.FromDays(30)) return $"{(int)d.TotalDays} d ago";
        return thenUtc.ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Tags: lowercase, letters/digits/dashes, at most 5, each at most 30 characters.</summary>
    public static List<string> Tags(string? raw)
        => (raw ?? string.Empty)
            .Split([',', ' ', '#', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => TagChars().Replace(t.ToLowerInvariant(), "-").Trim('-'))
            .Where(t => t.Length is > 0 and <= 30)
            .Distinct()
            .Take(5)
            .ToList();

    [GeneratedRegex(@"\n\s*\n")] private static partial Regex Paragraphs();
    [GeneratedRegex(@"`([^`\n]+)`")] private static partial Regex InlineCode();
    [GeneratedRegex(@"\*\*([^*\n]+)\*\*")] private static partial Regex Bold();
    [GeneratedRegex(@"\s+")] private static partial Regex Whitespace();
    [GeneratedRegex(@"[^a-z0-9+]+")] private static partial Regex TagChars();
}

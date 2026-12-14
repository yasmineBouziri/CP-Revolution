using System.Text.RegularExpressions;

namespace CpHub.Architecture.Tests;

public partial class ThemeAndViewModelTests
{
    [Fact]
    public void Theme_views_contain_no_hex_colours_or_inline_styles()
    {
        var themesDir = Path.Combine(FindRepoRoot(), "src", "CpHub.Web", "Themes");
        var violations = new List<string>();

        foreach (var view in Directory.GetFiles(themesDir, "*.cshtml", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(view);
            var rel = Path.GetRelativePath(themesDir, view);

            if (InlineStyleRegex().IsMatch(text))
                violations.Add($"{rel}: contains inline style=");

            if (HexColourRegex().IsMatch(text))
                violations.Add($"{rel}: contains hex colour");
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void Theme_css_outside_tokens_contains_no_hex_colours_or_colour_names()
    {
        var themesDir = Path.Combine(FindRepoRoot(), "src", "CpHub.Web", "Themes");
        var violations = new List<string>();

        foreach (var css in Directory.GetFiles(themesDir, "*.css", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(themesDir, css);
            if (rel.Contains("vendor", StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileName(css).Equals("tokens.css", StringComparison.OrdinalIgnoreCase))
                continue;

            var text = CssCommentRegex().Replace(File.ReadAllText(css), string.Empty);

            if (HexColourRegex().IsMatch(text))
                violations.Add($"{rel}: contains hex colour outside tokens.css");

            foreach (Match match in ColourNamePropertyValueRegex().Matches(text))
                violations.Add($"{rel}: contains colour literal '{match.Value.Trim()}'");
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void Every_public_module_ViewModel_is_documented_in_module_README()
    {
        var modulesDir = Path.Combine(FindRepoRoot(), "src", "Modules");
        var violations = new List<string>();

        foreach (var vmFile in Directory.GetFiles(modulesDir, "*.cs", SearchOption.AllDirectories))
        {
            var normalized = vmFile.Replace('\\', '/');
            if (!normalized.Contains("/Web/ViewModels/", StringComparison.OrdinalIgnoreCase))
                continue;

            var moduleDir = new DirectoryInfo(vmFile).Parent!.Parent!.Parent!;
            var readmePath = Path.Combine(moduleDir.FullName, "README.md");
            var readme = File.Exists(readmePath) ? File.ReadAllText(readmePath) : string.Empty;

            var source = File.ReadAllText(vmFile);
            foreach (Match m in PublicViewModelRegex().Matches(source))
            {
                var vmName = m.Groups[1].Value;
                if (!readme.Contains(vmName, StringComparison.Ordinal))
                    violations.Add($"{moduleDir.Name}: public ViewModel '{vmName}' is missing from README.md");
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CpHub.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("CpHub.sln not found");
    }

    [GeneratedRegex(@"\bstyle\s*=", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InlineStyleRegex();

    [GeneratedRegex(@"#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6})\b", RegexOptions.CultureInvariant)]
    private static partial Regex HexColourRegex();

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex CssCommentRegex();

    [GeneratedRegex(@":\s*(?:green|blue|red|yellow|white|black|orange|purple|pink|gray|grey)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ColourNamePropertyValueRegex();

    [GeneratedRegex(@"public\s+(?:sealed\s+)?(?:partial\s+)?(?:record|class)\s+([A-Za-z0-9_]+Vm)\b", RegexOptions.CultureInvariant)]
    private static partial Regex PublicViewModelRegex();
}

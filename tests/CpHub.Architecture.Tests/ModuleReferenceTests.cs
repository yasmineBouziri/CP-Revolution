using System.Xml.Linq;

namespace CpHub.Architecture.Tests;

public class ModuleReferenceTests
{
    [Fact]
    public void No_module_references_another_module()
    {
        var modulesDir = Path.Combine(FindRepoRoot(), "src", "Modules");
        var violations = new List<string>();

        foreach (var csproj in Directory.GetFiles(modulesDir, "*.csproj", SearchOption.AllDirectories))
        {
            var self = Path.GetFileNameWithoutExtension(csproj);
            var refs = XDocument.Load(csproj)
                .Descendants("ProjectReference")
                .Select(e => (string?)e.Attribute("Include") ?? "");

            foreach (var r in refs.Where(r => r.Contains("CpHub.Modules.")))
                violations.Add($"{self} references {Path.GetFileNameWithoutExtension(r.Replace('\\', '/'))}");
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
}
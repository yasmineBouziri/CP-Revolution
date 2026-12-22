using System.Text.RegularExpressions;

namespace CpHub.Modules.Community.Domain;

/// <summary>
/// Normalises a problem link so the same problem shared twice is detected (unique index on problem.urlKey).
/// Codeforces "problemset/problem/1900/A" and "contest/1900/problem/A" are the same problem.
/// </summary>
internal static partial class ProblemUrl
{
    public static ProblemRef? Parse(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            return null;

        var host = uri.Host.ToLowerInvariant();
        if (host.StartsWith("www.", StringComparison.Ordinal))
            host = host[4..];
        if (host.StartsWith("m", StringComparison.Ordinal) && host.EndsWith(".codeforces.com", StringComparison.Ordinal))
            host = "codeforces.com"; // m1.codeforces.com, m2...
        var path = uri.AbsolutePath.TrimEnd('/');

        var platform = host switch
        {
            "codeforces.com" => "Codeforces",
            "atcoder.jp" => "AtCoder",
            "cses.fi" => "CSES",
            "leetcode.com" => "LeetCode",
            "codechef.com" => "CodeChef",
            _ => "Other"
        };

        if (platform == "Codeforces")
        {
            var m = CodeforcesProblem().Match(path);
            if (m.Success)
                path = $"/problem/{m.Groups["contest"].Value}/{m.Groups["index"].Value.ToUpperInvariant()}";
        }
        else
        {
            path = path.ToLowerInvariant();
        }

        return new ProblemRef(uri.GetLeftPart(UriPartial.Path), host + path, platform);
    }

    [GeneratedRegex(@"^/(?:problemset/problem|contest|gym)/(?<contest>\d+)(?:/problem)?/(?<index>[A-Za-z]\d?)$", RegexOptions.IgnoreCase)]
    private static partial Regex CodeforcesProblem();
}

using System.Text.RegularExpressions;
using CpHub.Modules.Judge.Application;
using CpHub.SharedKernel;

namespace CpHub.Modules.Judge.Infrastructure;

/// <summary>
/// Basic forbidden-API scanner rejecting system, fork, network and file APIs (spec section 8.3).
/// </summary>
internal sealed partial class ForbiddenApiScanner : IForbiddenApiScanner
{
    private static readonly (Regex Pattern, string Label)[] Rules =
    [
        (SystemCallRegex(), "system()"),
        (PopenRegex(), "popen()"),
        (ForkRegex(), "fork()"),
        (ExecRegex(), "exec*()"),
        (FileIoRegex(), "file I/O APIs"),
        (SocketRegex(), "network/socket APIs"),
        (WinProcRegex(), "Windows process APIs")
    ];

    public Result Scan(string sourceCode)
    {
        if (string.IsNullOrWhiteSpace(sourceCode))
            return Result.Failure(new Error("Judge.EmptySource", "Source code cannot be empty."));

        foreach (var (pattern, label) in Rules)
        {
            if (pattern.IsMatch(sourceCode))
            {
                return Result.Failure(new Error(
                    "Judge.ForbiddenApi",
                    $"Forbidden API detected: {label} is not allowed in judge submissions."));
            }
        }

        return Result.Success();
    }

    [GeneratedRegex(@"\bsystem\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex SystemCallRegex();

    [GeneratedRegex(@"\b_?popen\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex PopenRegex();

    [GeneratedRegex(@"\bfork\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex ForkRegex();

    [GeneratedRegex(@"\bexec[lv][pe]?\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex ExecRegex();

    [GeneratedRegex(@"\b(fopen|freopen|ifstream|ofstream|fstream|remove|rename)\b", RegexOptions.CultureInvariant)]
    private static partial Regex FileIoRegex();

    [GeneratedRegex(@"(<sys/socket\.h>|<winsock2?\.h>|\bsocket\s*\(|\bconnect\s*\()", RegexOptions.CultureInvariant)]
    private static partial Regex SocketRegex();

    [GeneratedRegex(@"\b(CreateProcess[AW]?|ShellExecute[AW]?|WinExec)\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex WinProcRegex();
}

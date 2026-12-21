using CpHub.Modules.Judge.Infrastructure;

namespace CpHub.Modules.Judge.Tests;

public class OutputComparerTests
{
    [Fact]
    public void TokenOutputChecker_matches_when_whitespace_and_line_endings_differ()
    {
        var checker = new TokenOutputChecker();

        Assert.True(checker.Compare("5 \r\n6  \r\n\r\n", "5\n6"));
        Assert.True(checker.Compare("4   3\n2 1 ", "4 3 2 1"));
    }

    [Fact]
    public void TokenOutputChecker_rejects_when_tokens_differ()
    {
        var checker = new TokenOutputChecker();

        Assert.False(checker.Compare("5 7", "5 6"));
        Assert.False(checker.Compare("5", "5 6"));
    }

    [Fact]
    public void ForbiddenApiScanner_blocks_system_fork_file_and_socket_calls()
    {
        var scanner = new ForbiddenApiScanner();

        Assert.True(scanner.Scan("int main(){ system(\"dir\"); }").IsFailure);
        Assert.True(scanner.Scan("int main(){ fork(); }").IsFailure);
        Assert.True(scanner.Scan("#include <fstream>\nint main(){}").IsFailure);
        Assert.True(scanner.Scan("#include <sys/socket.h>\nint main(){}").IsFailure);
        Assert.True(scanner.Scan("#include <iostream>\nint main(){ int x; std::cin >> x; }").IsSuccess);
    }
}

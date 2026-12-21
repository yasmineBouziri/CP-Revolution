using CpHub.Modules.Judge.Application;

namespace CpHub.Modules.Judge.Infrastructure;

/// <summary>
/// Token-by-token output checker (spec section 8.3: "Check: token compare").
/// </summary>
internal sealed class TokenOutputChecker : IOutputChecker
{
    public bool Compare(string? actual, string? expected)
    {
        var actualTokens = Tokenize(actual);
        var expectedTokens = Tokenize(expected);

        if (actualTokens.Length != expectedTokens.Length)
            return false;

        for (var i = 0; i < actualTokens.Length; i++)
        {
            if (!string.Equals(actualTokens[i], expectedTokens[i], StringComparison.Ordinal))
                return false;
        }

        return true;
    }

    private static string[] Tokenize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];

        return text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    }
}

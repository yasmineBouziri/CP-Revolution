using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace CpHub.Infrastructure.Shared.Codeforces;

// Shapes of the public Codeforces API (https://codeforces.com/apiHelp). Only the fields we use.
public sealed record CfContest(int Id, string Name, string Phase, int DurationSeconds, long? StartTimeSeconds);
public sealed record CfProblem(int? ContestId, string? Index, string? Name);
public sealed record CfSubmission(long Id, int? ContestId, long CreationTimeSeconds, CfProblem Problem, string? Verdict);
public sealed record CfUser(string Handle, string? FirstName, string? LastName, string? Organization);

public sealed class CodeforcesOptions
{
    public const string Section = "Codeforces";

    public string BaseUrl { get; set; } = "https://codeforces.com/api/";
    /// <summary>Codeforces allows about one call every two seconds.</summary>
    public int MinSecondsBetweenCalls { get; set; } = 2;
    /// <summary>Offline demo mode: canned data, no network.</summary>
    public bool UseFake { get; set; }
}

/// <summary>The Codeforces HTTP API, as small typed calls. Decorated with rate limiting and caching (spec 3.9).</summary>
public interface ICodeforcesClient
{
    Task<IReadOnlyList<CfContest>> GetContestsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<CfSubmission>> GetUserStatusAsync(string handle, int count, CancellationToken ct = default);
    Task<CfUser?> GetUserAsync(string handle, CancellationToken ct = default);
}

public static partial class CodeforcesHandle
{
    public static bool IsValid(string? handle) => handle is not null && HandleRegex().IsMatch(handle);

    [GeneratedRegex("^[A-Za-z0-9_.-]{3,24}$")]
    private static partial Regex HandleRegex();
}

public sealed class CodeforcesApiException(string message) : Exception(message);

/// <summary>Plain HTTP implementation (typed HttpClient).</summary>
public sealed class HttpCodeforcesClient(HttpClient http) : ICodeforcesClient
{
    private sealed record Envelope<T>(string Status, string? Comment, T? Result);

    public async Task<IReadOnlyList<CfContest>> GetContestsAsync(CancellationToken ct = default)
        => await GetAsync<List<CfContest>>("contest.list?gym=false", ct) ?? [];

    public async Task<IReadOnlyList<CfSubmission>> GetUserStatusAsync(string handle, int count, CancellationToken ct = default)
    {
        EnsureHandle(handle);
        return await GetAsync<List<CfSubmission>>(
            $"user.status?handle={Uri.EscapeDataString(handle)}&from=1&count={Math.Clamp(count, 1, 10000)}", ct) ?? [];
    }

    public async Task<CfUser?> GetUserAsync(string handle, CancellationToken ct = default)
    {
        EnsureHandle(handle);
        try
        {
            var users = await GetAsync<List<CfUser>>($"user.info?handles={Uri.EscapeDataString(handle)}", ct);
            return users?.FirstOrDefault();
        }
        catch (CodeforcesApiException ex) when (ex.Message.Contains("not found", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
    }

    private async Task<T?> GetAsync<T>(string path, CancellationToken ct)
    {
        using var response = await http.GetAsync(path, ct);
        var body = await response.Content.ReadFromJsonAsync<Envelope<T>>(cancellationToken: ct)
                   ?? throw new CodeforcesApiException("Empty response from Codeforces");
        if (!string.Equals(body.Status, "OK", StringComparison.OrdinalIgnoreCase))
            throw new CodeforcesApiException(body.Comment ?? $"Codeforces answered {(int)response.StatusCode}");
        return body.Result;
    }

    private static void EnsureHandle(string handle)
    {
        if (!CodeforcesHandle.IsValid(handle))
            throw new ArgumentException("Invalid Codeforces handle", nameof(handle));
    }
}

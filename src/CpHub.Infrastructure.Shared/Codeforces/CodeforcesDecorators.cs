using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace CpHub.Infrastructure.Shared.Codeforces;

/// <summary>Decorator: keeps at least N seconds between two real calls (Codeforces' published limit).</summary>
public sealed class RateLimitedCodeforcesClient(ICodeforcesClient inner, IOptions<CodeforcesOptions> options) : ICodeforcesClient
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static DateTime _lastCallUtc = DateTime.MinValue;

    public Task<IReadOnlyList<CfContest>> GetContestsAsync(CancellationToken ct = default)
        => ThrottleAsync(() => inner.GetContestsAsync(ct), ct);

    public Task<IReadOnlyList<CfSubmission>> GetUserStatusAsync(string handle, int count, CancellationToken ct = default)
        => ThrottleAsync(() => inner.GetUserStatusAsync(handle, count, ct), ct);

    public Task<CfUser?> GetUserAsync(string handle, CancellationToken ct = default)
        => ThrottleAsync(() => inner.GetUserAsync(handle, ct), ct);

    private async Task<T> ThrottleAsync<T>(Func<Task<T>> call, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var wait = _lastCallUtc.AddSeconds(options.Value.MinSecondsBetweenCalls) - DateTime.UtcNow;
            if (wait > TimeSpan.Zero)
                await Task.Delay(wait, ct);
            return await call();
        }
        finally
        {
            _lastCallUtc = DateTime.UtcNow;
            Gate.Release();
        }
    }
}

/// <summary>Decorator: caches the contest list and recent submissions. Profile lookups (verification) are never cached.</summary>
public sealed class CachingCodeforcesClient(ICodeforcesClient inner, IMemoryCache cache) : ICodeforcesClient
{
    public async Task<IReadOnlyList<CfContest>> GetContestsAsync(CancellationToken ct = default)
        => await cache.GetOrCreateAsync("cf:contests", e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30);
            return inner.GetContestsAsync(ct);
        }) ?? [];

    public async Task<IReadOnlyList<CfSubmission>> GetUserStatusAsync(string handle, int count, CancellationToken ct = default)
        => await cache.GetOrCreateAsync($"cf:status:{handle.ToLowerInvariant()}:{count}", e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2);
            return inner.GetUserStatusAsync(handle, count, ct);
        }) ?? [];

    public Task<CfUser?> GetUserAsync(string handle, CancellationToken ct = default)
        => inner.GetUserAsync(handle, ct);
}

/// <summary>Offline stand-in (Codeforces:UseFake=true): a few upcoming rounds and accepted submissions for any handle.</summary>
public sealed class FakeCodeforcesClient : ICodeforcesClient
{
    /// <summary>Fake profiles keep the verification code in their first name once "set" by a test or demo.</summary>
    public static readonly Dictionary<string, string> FirstNames = new(StringComparer.OrdinalIgnoreCase);

    public Task<IReadOnlyList<CfContest>> GetContestsAsync(CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        long At(int days, int hourUtc) => new DateTimeOffset(now.Date.AddDays(days).AddHours(hourUtc), TimeSpan.Zero).ToUnixTimeSeconds();
        IReadOnlyList<CfContest> list =
        [
            new(2101, "Codeforces Round (Div. 2)", "BEFORE", 7200, At(2, 14)),
            new(2102, "Educational Codeforces Round", "BEFORE", 7200, At(5, 14)),
            new(2103, "Codeforces Round (Div. 3)", "BEFORE", 8100, At(9, 14)),
            new(2090, "Codeforces Round (Div. 1)", "FINISHED", 7200, At(-3, 14))
        ];
        return Task.FromResult(list);
    }

    public Task<IReadOnlyList<CfSubmission>> GetUserStatusAsync(string handle, int count, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        IReadOnlyList<CfSubmission> list = Enumerable.Range(0, Math.Min(count, 12))
            .Select(i => new CfSubmission(
                Id: 900000 + i,
                ContestId: 1900 + i,
                CreationTimeSeconds: now.AddDays(-i * 2).ToUnixTimeSeconds(),
                Problem: new CfProblem(1900 + i, i % 2 == 0 ? "A" : "B", $"Fake problem {i}"),
                Verdict: i % 4 == 3 ? "WRONG_ANSWER" : "OK"))
            .ToList();
        return Task.FromResult(list);
    }

    public Task<CfUser?> GetUserAsync(string handle, CancellationToken ct = default)
        => Task.FromResult<CfUser?>(new CfUser(handle, FirstNames.GetValueOrDefault(handle), null, null));
}

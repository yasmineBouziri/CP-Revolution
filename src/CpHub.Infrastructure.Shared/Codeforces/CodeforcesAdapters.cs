using CpHub.Contracts;

namespace CpHub.Infrastructure.Shared.Codeforces;

/// <summary>Adapter (spec 3.9): Codeforces contests as an <see cref="IContestSource"/> for the Calendar import job.</summary>
public sealed class CodeforcesContestSource(ICodeforcesClient client) : IContestSource
{
    public const string Key = "codeforces";

    public async Task<IReadOnlyList<ContestInfo>> GetUpcomingAsync(CancellationToken ct = default)
    {
        var contests = await client.GetContestsAsync(ct);
        return contests
            .Where(c => c.Phase == "BEFORE" && c.StartTimeSeconds is not null)
            .Select(c =>
            {
                var start = DateTimeOffset.FromUnixTimeSeconds(c.StartTimeSeconds!.Value).UtcDateTime;
                return new ContestInfo(
                    ExternalId: c.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    Title: c.Name,
                    StartUtc: start,
                    EndUtc: start.AddSeconds(c.DurationSeconds),
                    Url: $"https://codeforces.com/contests/{c.Id}",
                    Mode: EventMode.Online);
            })
            .OrderBy(c => c.StartUtc)
            .ToList();
    }
}

/// <summary>Adapter: accepted Codeforces submissions as an <see cref="ISubmissionSource"/> for the Progress sync job.</summary>
public sealed class CodeforcesSubmissionSource(ICodeforcesClient client) : ISubmissionSource
{
    public const string Key = "codeforces";

    public async Task<IReadOnlyList<ExternalSubmission>> GetAcceptedAsync(string handle, CancellationToken ct = default)
    {
        var submissions = await client.GetUserStatusAsync(handle, 200, ct);
        return submissions
            .Where(s => s.Verdict == "OK")
            .Select(s => new ExternalSubmission(
                ExternalId: s.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ProblemKey: $"{s.Problem.ContestId}{s.Problem.Index}",
                SubmittedAtUtc: DateTimeOffset.FromUnixTimeSeconds(s.CreationTimeSeconds).UtcDateTime))
            .ToList();
    }
}

using System.Security.Cryptography;
using CpHub.Infrastructure.Shared.Codeforces;
using CpHub.Modules.Progress.Domain;
using CpHub.SharedKernel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CpHub.Modules.Progress.Application;

internal static class ProgressErrors
{
    public static readonly Error InvalidHandle = new("Progress.InvalidHandle", "That does not look like a Codeforces handle.");
    public static readonly Error HandleTaken = new("Progress.HandleTaken", "This handle is already linked to another account.");
    public static readonly Error NoAccount = new("Progress.NoAccount", "Link a Codeforces handle first.");
    public static readonly Error NotFoundOnCodeforces = new("Progress.NotFound", "Codeforces does not know this handle.");
    public static readonly Error CodeMissing = new("Progress.CodeMissing", "The code is not in your Codeforces profile yet. Put it in your first name, last name or organisation, save, then try again.");
    public static readonly Error CodeforcesDown = new("Progress.CodeforcesDown", "Codeforces could not be reached. Try again in a minute.");
}

internal sealed record LinkHandleCommand(int UserId, string Handle);

/// <summary>Step 1: save the handle (unverified) with a code the user puts in their Codeforces profile.</summary>
internal sealed class LinkHandleHandler(IProgressStore store, IOptions<CodeforcesOptions> cfOptions)
{
    public async Task<Result<LinkedAccount>> HandleAsync(LinkHandleCommand command, CancellationToken ct = default)
    {
        var handle = command.Handle?.Trim() ?? string.Empty;
        if (!CodeforcesHandle.IsValid(handle))
            return Result.Failure<LinkedAccount>(ProgressErrors.InvalidHandle);

        var owner = await store.FindAccountByHandleAsync(Platforms.Codeforces, handle, ct);
        if (owner is not null && owner.UserId != command.UserId)
            return Result.Failure<LinkedAccount>(ProgressErrors.HandleTaken);

        await store.RemoveAccountAsync(command.UserId, Platforms.Codeforces, ct); // one handle per platform
        var code = "cphub-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(3)).ToLowerInvariant();
        var account = await store.AddAccountAsync(command.UserId, Platforms.Codeforces, handle, code, ct);

        // Offline demo mode: pretend the user pasted the code into their profile.
        if (cfOptions.Value.UseFake)
            FakeCodeforcesClient.FirstNames[handle] = code;

        return Result.Success(account);
    }
}

internal sealed record VerifyHandleCommand(int UserId);

/// <summary>Step 2: the handle is verified when its Codeforces profile shows the code; then a first sync runs.</summary>
internal sealed class VerifyHandleHandler(IProgressStore store, ICodeforcesClient codeforces, CodeforcesSync sync, ILogger<VerifyHandleHandler> logger)
{
    public async Task<Result> HandleAsync(VerifyHandleCommand command, CancellationToken ct = default)
    {
        var account = await store.GetAccountAsync(command.UserId, Platforms.Codeforces, ct);
        if (account is null)
            return Result.Failure(ProgressErrors.NoAccount);
        if (account.IsVerified)
            return Result.Success();

        CfUser? profile;
        try
        {
            profile = await codeforces.GetUserAsync(account.Handle, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or CodeforcesApiException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Codeforces verification call failed");
            return Result.Failure(ProgressErrors.CodeforcesDown);
        }

        if (profile is null)
            return Result.Failure(ProgressErrors.NotFoundOnCodeforces);

        var fields = new[] { profile.FirstName, profile.LastName, profile.Organization };
        if (!fields.Any(f => f?.Contains(account.VerificationCode, StringComparison.OrdinalIgnoreCase) == true))
            return Result.Failure(ProgressErrors.CodeMissing);

        account.IsVerified = true;
        await store.UpdateAccountAsync(account, ct);
        await sync.SyncAsync(account, ct);
        return Result.Success();
    }
}

internal sealed record UnlinkHandleCommand(int UserId);

/// <summary>Removes the link. Activities already recorded stay: the streak and XP do not drop.</summary>
internal sealed class UnlinkHandleHandler(IProgressStore store)
{
    public Task HandleAsync(UnlinkHandleCommand command, CancellationToken ct = default)
        => store.RemoveAccountAsync(command.UserId, Platforms.Codeforces, ct);
}

using CpHub.Infrastructure.Shared.Codeforces;
using CpHub.Modules.Progress.Application;
using CpHub.Modules.Progress.Web.ViewModels;
using CpHub.SharedKernel;
using Microsoft.Extensions.Options;

namespace CpHub.Modules.Progress.Web;

/// <summary>Public door from the controller and ViewComponents to the internal use cases (Judge module pattern).</summary>
public interface IProgressPages
{
    Task<LinkedAccountsPageVm> AccountsPageAsync(int userId, string? message, bool isError, CancellationToken ct = default);
    Task<Result> LinkAsync(int userId, string handle, CancellationToken ct = default);
    Task<Result> VerifyAsync(int userId, CancellationToken ct = default);
    Task UnlinkAsync(int userId, CancellationToken ct = default);
    Task<int> SyncNowAsync(int userId, CancellationToken ct = default);

    Task<LinkedAccountsVm> AccountsAsync(int userId, bool canManage, CancellationToken ct = default);
    Task<ProgressTilesVm> TilesAsync(int userId, CancellationToken ct = default);
    Task<HeatmapVm> HeatmapAsync(int userId, CancellationToken ct = default);
    Task<BadgesVm> BadgesAsync(int userId, CancellationToken ct = default);
    Task<WeeklyRankingVm> WeeklyRankingAsync(int? viewerId, CancellationToken ct = default);
}

internal sealed class ProgressPages(
    ProgressQueries queries,
    LinkHandleHandler link,
    VerifyHandleHandler verify,
    UnlinkHandleHandler unlink,
    CodeforcesSync sync,
    IProgressStore store,
    IOptions<CodeforcesOptions> cfOptions) : IProgressPages
{
    public async Task<LinkedAccountsPageVm> AccountsPageAsync(int userId, string? message, bool isError, CancellationToken ct = default)
        => new(await queries.AccountsAsync(userId, true, ct), await queries.TilesAsync(userId, ct), await queries.HeatmapAsync(userId, ct),
            await queries.BadgesAsync(userId, ct), message, isError, cfOptions.Value.UseFake);

    public async Task<Result> LinkAsync(int userId, string handle, CancellationToken ct = default)
    {
        var r = await link.HandleAsync(new LinkHandleCommand(userId, handle), ct);
        return r.IsSuccess ? Result.Success() : Result.Failure(r.Error);
    }

    public Task<Result> VerifyAsync(int userId, CancellationToken ct = default) => verify.HandleAsync(new VerifyHandleCommand(userId), ct);
    public Task UnlinkAsync(int userId, CancellationToken ct = default) => unlink.HandleAsync(new UnlinkHandleCommand(userId), ct);

    public async Task<int> SyncNowAsync(int userId, CancellationToken ct = default)
    {
        var account = await store.GetAccountAsync(userId, Domain.Platforms.Codeforces, ct);
        return account is null ? 0 : await sync.SyncAsync(account, ct);
    }

    public Task<LinkedAccountsVm> AccountsAsync(int userId, bool canManage, CancellationToken ct = default) => queries.AccountsAsync(userId, canManage, ct);
    public Task<ProgressTilesVm> TilesAsync(int userId, CancellationToken ct = default) => queries.TilesAsync(userId, ct);
    public Task<HeatmapVm> HeatmapAsync(int userId, CancellationToken ct = default) => queries.HeatmapAsync(userId, ct);
    public Task<BadgesVm> BadgesAsync(int userId, CancellationToken ct = default) => queries.BadgesAsync(userId, ct);
    public Task<WeeklyRankingVm> WeeklyRankingAsync(int? viewerId, CancellationToken ct = default) => queries.WeeklyRankingAsync(viewerId, ct);
}

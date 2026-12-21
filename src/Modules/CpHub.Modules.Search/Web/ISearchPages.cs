using CpHub.Modules.Search.Web.ViewModels;

namespace CpHub.Modules.Search.Web;

public interface ISearchPages
{
    Task<SearchResultsVm> SearchAsync(string? query, CancellationToken ct = default);
}

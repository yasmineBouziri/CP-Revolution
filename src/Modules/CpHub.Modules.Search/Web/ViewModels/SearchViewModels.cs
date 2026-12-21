namespace CpHub.Modules.Search.Web.ViewModels;

public sealed record SearchHitVm(
    string Kind,
    string Title,
    string Url,
    string? Snippet);

public sealed record SearchGroupVm(
    string Kind,
    string Label,
    IReadOnlyList<SearchHitVm> Hits);

public sealed record SearchResultsVm(
    string Query,
    IReadOnlyList<SearchGroupVm> Groups,
    int TotalCount,
    bool IsKidMode);

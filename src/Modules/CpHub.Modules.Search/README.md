# Search module

Composite navbar search across topics, problems, posts, and resources (spec section 6.2). Owns no database tables.

## Contracts used
- `ISearchSource` (one per contributing module: Curriculum, Judge, Community, Resources, etc.)
- `ICurrentUser` (enforces kid visibility: kids never see non-kid content)

## Routes
- `GET /search?q=<query>` — grouped search results page

## Screen contracts (ViewModels)
- `SearchResultsVm(string Query, IReadOnlyList<SearchGroupVm> Groups, int TotalCount, bool IsKidMode)`
- `SearchGroupVm(string Kind, string Label, IReadOnlyList<SearchHitVm> Hits)`
- `SearchHitVm(string Kind, string Title, string Url, string? Snippet)`

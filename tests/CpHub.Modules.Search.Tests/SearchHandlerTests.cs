using CpHub.Contracts;
using CpHub.Modules.Search.Application;
using Microsoft.Extensions.Logging.Abstractions;

namespace CpHub.Modules.Search.Tests;

public sealed class SearchHandlerTests
{
    [Fact]
    public async Task Empty_query_returns_empty_without_calling_sources()
    {
        var source = new FakeSearchSource("problem", [new SearchHit("problem", "Two Sum", "/practice/two-sum", null)]);
        var handler = new SearchHandler([source], new FakeCurrentUser(isKid: false), NullLogger<SearchHandler>.Instance);

        var result = await handler.HandleAsync(new SearchQuery("   "));

        Assert.Equal(string.Empty, result.Query);
        Assert.Empty(result.Groups);
        Assert.Equal(0, result.TotalCount);
        Assert.Equal(0, source.Calls);
    }

    [Fact]
    public async Task Aggregates_multiple_sources_and_groups_by_kind()
    {
        var problems = new FakeSearchSource("problem",
        [
            new SearchHit("problem", "Binary Search", "/practice/binary-search", "Find target in sorted array")
        ]);
        var topics = new FakeSearchSource("topic",
        [
            new SearchHit("topic", "Binary Search on Answer", "/learn/binary-search", "Lesson 4")
        ]);

        var handler = new SearchHandler([problems, topics], new FakeCurrentUser(isKid: false), NullLogger<SearchHandler>.Instance);

        var result = await handler.HandleAsync(new SearchQuery("binary"));

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(2, result.Groups.Count);
        Assert.Equal("topic", result.Groups[0].Kind);
        Assert.Equal("problem", result.Groups[1].Kind);
    }

    [Fact]
    public async Task Failing_source_is_skipped_and_other_sources_still_return()
    {
        var failing = new ThrowingSearchSource("community");
        var problems = new FakeSearchSource("problem",
        [
            new SearchHit("problem", "Two Pointers", "/practice/two-pointers", null)
        ]);

        var handler = new SearchHandler([failing, problems], new FakeCurrentUser(isKid: false), NullLogger<SearchHandler>.Instance);

        var result = await handler.HandleAsync(new SearchQuery("pointers"));

        Assert.Equal(1, result.TotalCount);
        Assert.Single(result.Groups);
        Assert.Equal("Two Pointers", result.Groups[0].Hits[0].Title);
    }

    [Fact]
    public async Task Kid_user_never_sees_non_kid_content()
    {
        var problems = new FakeSearchSource("problem",
        [
            new SearchHit("problem", "Hard DP", "/practice/hard-dp", null)
        ]);
        var kids = new FakeSearchSource("kids",
        [
            new SearchHit("kids", "Lantern Souk", "/kids/quest/1", "Light 3 lanterns")
        ]);

        var handler = new SearchHandler([problems, kids], new FakeCurrentUser(isKid: true), NullLogger<SearchHandler>.Instance);

        var result = await handler.HandleAsync(new SearchQuery("lantern"));

        Assert.True(result.IsKidMode);
        Assert.Equal(1, result.TotalCount);
        Assert.Single(result.Groups);
        Assert.Equal("kids", result.Groups[0].Kind);
        Assert.Equal(0, problems.Calls);
    }

    private sealed class FakeSearchSource(string kind, IReadOnlyList<SearchHit> hits) : ISearchSource
    {
        public string Kind => kind;
        public int Calls { get; private set; }

        public Task<IReadOnlyList<SearchHit>> SearchAsync(string text, int max, CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult(hits);
        }
    }

    private sealed class ThrowingSearchSource(string kind) : ISearchSource
    {
        public string Kind => kind;

        public Task<IReadOnlyList<SearchHit>> SearchAsync(string text, int max, CancellationToken ct = default)
            => throw new InvalidOperationException("Source unavailable");
    }

    private sealed class FakeCurrentUser(bool isKid) : ICurrentUser
    {
        public int? UserId => 1;
        public bool IsKid => isKid;
        public LevelKey? Level => LevelKey.Beginner;
        public bool IsInRole(string role) => false;
    }
}

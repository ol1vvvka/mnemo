using Mnemo.Application.Search;

namespace Mnemo.UnitTests.Search;

public sealed class CacheKeyTests
{
    [Fact]
    public void Key_IsStableForEquivalentTermsAndChangesWithCorpusRevision()
    {
        var spec = new SearchSpec(["sqlite", "sql"], null, null, null, null, null, "relevance", 1, 20);
        var equivalent = spec with { Terms = ["sql", "sqlite", "sql"] };

        Assert.Equal(SearchCacheKey.Create(spec, 5, "bm25"), SearchCacheKey.Create(equivalent, 5, "bm25"));
        Assert.NotEqual(SearchCacheKey.Create(spec, 5, "bm25"), SearchCacheKey.Create(spec, 6, "bm25"));
    }

    [Fact]
    public void Key_IsolatesFiltersPagesAndScorers()
    {
        var spec = new SearchSpec(["sql"], null, null, null, null, null, "relevance", 1, 20);
        var key = SearchCacheKey.Create(spec, 5, "bm25");

        Assert.NotEqual(key, SearchCacheKey.Create(spec with { Category = "db" }, 5, "bm25"));
        Assert.NotEqual(key, SearchCacheKey.Create(spec with { Page = 2 }, 5, "bm25"));
        Assert.NotEqual(key, SearchCacheKey.Create(spec with { Sort = "title" }, 5, "bm25"));
        Assert.NotEqual(key, SearchCacheKey.Create(spec, 5, "tfidf"));
        Assert.DoesNotContain("sql", key, StringComparison.OrdinalIgnoreCase);
    }
}

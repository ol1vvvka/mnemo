using System.Security.Cryptography;
using System.Text.Json;

namespace Mnemo.Application.Search;

public interface ISearchCache
{
    Task<SearchPage?> GetAsync(string key, CancellationToken cancellationToken);
    Task SetAsync(string key, SearchPage page, CancellationToken cancellationToken);
}

public sealed class NoSearchCache : ISearchCache
{
    public Task<SearchPage?> GetAsync(string key, CancellationToken cancellationToken) =>
        Task.FromResult<SearchPage?>(null);

    public Task SetAsync(string key, SearchPage page, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}

public static class SearchCacheKey
{
    public static string Create(SearchSpec spec, long revision, string scorer)
    {
        var normalized = spec with { Terms = spec.Terms.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray() };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new { Schema = 1, Revision = revision, Scorer = scorer, Spec = normalized });
        return "mnemo:search:v1:" + Convert.ToHexString(SHA256.HashData(bytes));
    }
}

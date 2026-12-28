using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging.Abstractions;
using Mnemo.Application.Search;
using Mnemo.Infrastructure.Search;

namespace Mnemo.UnitTests.Search;

public sealed class RedisSearchCacheTests
{
    [Fact]
    public async Task UnavailableRedis_FallsBackWithoutFailingSearch()
    {
        var cache = new RedisSearchCache(new UnavailableCache(), NullLogger<RedisSearchCache>.Instance);

        Assert.Null(await cache.GetAsync("synthetic-key", CancellationToken.None));
        await cache.SetAsync("synthetic-key", new SearchPage([], 0, 1, 20, 1, "bm25"), CancellationToken.None);
    }

    private sealed class UnavailableCache : IDistributedCache
    {
        public byte[]? Get(string key) => throw new TimeoutException();
        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) =>
            Task.FromException<byte[]?>(new TimeoutException());
        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => throw new TimeoutException();
        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default) =>
            Task.FromException(new TimeoutException());
        public void Refresh(string key) => throw new TimeoutException();
        public Task RefreshAsync(string key, CancellationToken token = default) => Task.FromException(new TimeoutException());
        public void Remove(string key) => throw new TimeoutException();
        public Task RemoveAsync(string key, CancellationToken token = default) => Task.FromException(new TimeoutException());
    }
}

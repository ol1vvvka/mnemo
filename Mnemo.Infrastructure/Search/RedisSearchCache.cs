using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Mnemo.Application.Search;
using StackExchange.Redis;

namespace Mnemo.Infrastructure.Search;

public sealed class RedisSearchCache(IDistributedCache cache, ILogger<RedisSearchCache> logger) : ISearchCache
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    private const int MaxEntryBytes = 1_048_576;

    public async Task<SearchPage?> GetAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            var bytes = await cache.GetAsync(key, cancellationToken);
            return bytes is { Length: > 0 and <= MaxEntryBytes }
                ? JsonSerializer.Deserialize<SearchPage>(bytes)
                : null;
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException or JsonException ||
                                   ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Кэш поиска недоступен или повреждён; используется PostgreSQL.");
            return null;
        }
    }

    public async Task SetAsync(string key, SearchPage page, CancellationToken cancellationToken)
    {
        try
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(page with { CacheHit = false });
            if (bytes.Length > MaxEntryBytes)
                return;

            await cache.SetAsync(key, bytes, new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = Lifetime
            }, cancellationToken);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException ||
                                   ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Не удалось сохранить результат в кэш поиска.");
        }
    }
}

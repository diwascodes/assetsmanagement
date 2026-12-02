using Microsoft.Extensions.Caching.Memory;

namespace Iats.Infrastructure.Common.Caching;

public sealed class MemoryCacheService(IMemoryCache cache) : ICacheService
{
    private static readonly TimeSpan DefaultExpiration = TimeSpan.FromMinutes(5);

    public async Task<T> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        TimeSpan? expiration = null,
        CancellationToken cancellationToken = default)
    {
        if (cache.TryGetValue(key, out T? cached) && cached is not null)
            return cached;

        var value = await factory(cancellationToken);
        cache.Set(key, value, expiration ?? DefaultExpiration);
        return value;
    }

    public void Remove(string key) => cache.Remove(key);
}

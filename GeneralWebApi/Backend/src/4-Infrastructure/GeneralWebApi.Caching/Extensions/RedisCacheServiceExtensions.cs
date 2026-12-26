using GeneralWebApi.Caching.Services;

namespace GeneralWebApi.Caching.Extensions;

public static class RedisCacheServiceExtensions
{
    /// <summary>
    /// Read a value from the cache, or create and store it. Without Redis the value is created every time.
    /// </summary>
    public static async Task<T> GetOrCreateAsync<T>(this IRedisCacheService cache, string key, TimeSpan expiry, Func<Task<T>> create)
        where T : class
    {
        var cached = await cache.GetAsync<T>(key);
        if (cached != null)
        {
            return cached;
        }

        var value = await create();
        await cache.SetAsync(key, value, expiry);
        return value;
    }
}

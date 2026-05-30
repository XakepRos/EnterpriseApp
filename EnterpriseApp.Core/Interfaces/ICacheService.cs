namespace EnterpriseApp.Core.Interfaces;


// Cache abstraction — swap between MemoryCache and Redis without changing callers.
// Open/Closed Principle: extend caching strategy without modifying consumers.
public interface ICacheService
{
    Task<T?> GetAsync<T>(string key, CancellationToken ct = default) where T : class;
    Task SetAsync<T>(string key, T value, TimeSpan? expiry = null, CancellationToken ct = default) where T : class;
    Task RemoveAsync(string key, CancellationToken ct = default);
    Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default);
}

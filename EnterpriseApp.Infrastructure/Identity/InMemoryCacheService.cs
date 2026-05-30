using System.Collections.Concurrent;
using System.Text.Json;
using EnterpriseApp.Core.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace EnterpriseApp.Infrastructure.Identity;

// IMemoryCache-backed cache service.
// Replace with RedisCacheService for distributed/multi-node deployments.
public class InMemoryCacheService : ICacheService
{
    private readonly IMemoryCache _cache;
    private readonly ILogger<InMemoryCacheService> _logger;
    // Track keys for prefix-based eviction
    private readonly ConcurrentDictionary<string, byte> _keys = new();

    private static readonly TimeSpan DefaultExpiry = TimeSpan.FromMinutes(5);

    public InMemoryCacheService(IMemoryCache cache, ILogger<InMemoryCacheService> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public Task<T?> GetAsync<T>(string key, CancellationToken ct = default) where T : class
    {
        if (_cache.TryGetValue(key, out string? json) && json != null)
        {
            try
            {
                return Task.FromResult(JsonSerializer.Deserialize<T>(json));
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "Cache deserialization failed for key {Key}", key);
            }
        }
        return Task.FromResult<T?>(null);
    }

    public Task SetAsync<T>(string key, T value, TimeSpan? expiry = null, CancellationToken ct = default) where T : class
    {
        var options = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(expiry ?? DefaultExpiry)
            .RegisterPostEvictionCallback((k, _, _, _) => _keys.TryRemove(k.ToString()!, out _));

        _cache.Set(key, JsonSerializer.Serialize(value), options);
        _keys.TryAdd(key, 0);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key, CancellationToken ct = default)
    {
        _cache.Remove(key);
        _keys.TryRemove(key, out _);
        return Task.CompletedTask;
    }

    public Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default)
    {
        var matching = _keys.Keys.Where(k => k.StartsWith(prefix)).ToList();
        foreach (var key in matching)
        {
            _cache.Remove(key);
            _keys.TryRemove(key, out _);
        }
        _logger.LogDebug("Cache evicted {Count} keys with prefix '{Prefix}'", matching.Count, prefix);
        return Task.CompletedTask;
    }
}

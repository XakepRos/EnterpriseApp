using EnterpriseApp.Application.DTOs;
using EnterpriseApp.Application.Services;
using EnterpriseApp.Core.Common;
using EnterpriseApp.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace EnterpriseApp.Infrastructure.Identity;


// Decorator pattern: wraps IProductService with cache-aside caching.
// Registered over the real ProductService — callers don't know the difference.
// Demonstrates OCP: adds caching without touching the original service.

public class CachedProductService : IProductService
{
    private readonly IProductService _inner;
    private readonly ICacheService _cache;
    private readonly ILogger<CachedProductService> _logger;

    private static string ProductKey(int id) => $"product:{id}";
    private const string ProductListPrefix = "product:list:";

    public CachedProductService(IProductService inner, ICacheService cache, ILogger<CachedProductService> logger)
    {
        _inner = inner;
        _cache = cache;
        _logger = logger;
    }

    public async Task<ApiResponse<ProductDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var cached = await _cache.GetAsync<ApiResponse<ProductDto>>(ProductKey(id), ct);
        if (cached != null)
        {
            _logger.LogDebug("Cache HIT: product:{Id}", id);
            return cached;
        }

        var result = await _inner.GetByIdAsync(id, ct);
        if (result.Success && result.Data != null)
            await _cache.SetAsync(ProductKey(id), result, TimeSpan.FromMinutes(5), ct);

        return result;
    }

    public async Task<ApiResponse<PagedResponse<ProductDto>>> GetAllAsync(ProductFilterDto filter, CancellationToken ct = default)
    {
        // Cache list queries for 2 min (shorter — more volatile)
        var key = $"{ProductListPrefix}{filter.PageNumber}:{filter.PageSize}:{filter.SearchTerm}:{filter.CategoryId}";
        var cached = await _cache.GetAsync<ApiResponse<PagedResponse<ProductDto>>>(key, ct);
        if (cached != null) return cached;

        var result = await _inner.GetAllAsync(filter, ct);
        if (result.Success)
            await _cache.SetAsync(key, result, TimeSpan.FromMinutes(2), ct);

        return result;
    }

    public async Task<ApiResponse<ProductDto>> CreateAsync(CreateProductDto dto, string createdBy, CancellationToken ct = default)
    {
        var result = await _inner.CreateAsync(dto, createdBy, ct);
        if (result.Success) await _cache.RemoveByPrefixAsync(ProductListPrefix, ct);
        return result;
    }

    public async Task<ApiResponse<ProductDto>> UpdateAsync(int id, UpdateProductDto dto, string updatedBy, CancellationToken ct = default)
    {
        var result = await _inner.UpdateAsync(id, dto, updatedBy, ct);
        if (result.Success)
        {
            await _cache.RemoveAsync(ProductKey(id), ct);
            await _cache.RemoveByPrefixAsync(ProductListPrefix, ct);
        }
        return result;
    }

    public async Task<ApiResponse<bool>> DeleteAsync(int id, string deletedBy, CancellationToken ct = default)
    {
        var result = await _inner.DeleteAsync(id, deletedBy, ct);
        if (result.Success)
        {
            await _cache.RemoveAsync(ProductKey(id), ct);
            await _cache.RemoveByPrefixAsync(ProductListPrefix, ct);
        }
        return result;
    }

    public Task<ApiResponse<IEnumerable<ProductDto>>> GetLowStockAsync(int threshold, CancellationToken ct = default)
        => _inner.GetLowStockAsync(threshold, ct); // Not cached — real-time report
}

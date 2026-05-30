using EnterpriseApp.Core.Common;
using EnterpriseApp.Core.Entities;

namespace EnterpriseApp.Core.Interfaces;

// Product-specific repository with advanced query methods.
public interface IProductRepository : IRepository<Product>
{
    Task<PagedResponse<Product>> GetProductsWithCategoryAsync(int pageNumber, int pageSize,
        string? searchTerm = null, int? categoryId = null, CancellationToken ct = default);
    Task<Product?> GetBySkuAsync(string sku, CancellationToken ct = default);
    Task<IEnumerable<Product>> GetByCategoryAsync(int categoryId, CancellationToken ct = default);
    Task<bool> IsSkuUniqueAsync(string sku, int? excludeId = null, CancellationToken ct = default);
    // Stored procedure call
    Task<IEnumerable<Product>> GetLowStockProductsAsync(int threshold, CancellationToken ct = default);
}

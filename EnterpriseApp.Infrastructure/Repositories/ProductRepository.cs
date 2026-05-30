using EnterpriseApp.Core.Common;
using EnterpriseApp.Core.Entities;
using EnterpriseApp.Core.Interfaces;
using EnterpriseApp.Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseApp.Infrastructure.Repositories;


// Product repository with advanced queries and stored procedure integration.
// Demonstrates N-Tier architecture with SP calls for DB-side performance.

public class ProductRepository : BaseRepository<Product>, IProductRepository
{
    public ProductRepository(ApplicationDbContext context) : base(context) { }

    public async Task<PagedResponse<Product>> GetProductsWithCategoryAsync(
        int pageNumber, int pageSize, string? searchTerm = null, int? categoryId = null, CancellationToken ct = default)
    {
        var query = _context.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchTerm))
            query = query.Where(p =>
                p.Name.Contains(searchTerm) ||
                p.SKU.Contains(searchTerm) ||
                p.Description.Contains(searchTerm));

        if (categoryId.HasValue)
            query = query.Where(p => p.CategoryId == categoryId.Value);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(p => p.Name)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedResponse<Product>
        {
            Items = items, TotalCount = total, PageNumber = pageNumber, PageSize = pageSize
        };
    }

    public async Task<Product?> GetBySkuAsync(string sku, CancellationToken ct = default)
        => await _dbSet.Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.SKU == sku, ct);

    public async Task<IEnumerable<Product>> GetByCategoryAsync(int categoryId, CancellationToken ct = default)
        => await _dbSet.AsNoTracking()
            .Include(p => p.Category)
            .Where(p => p.CategoryId == categoryId)
            .OrderBy(p => p.Name)
            .ToListAsync(ct);

    public async Task<bool> IsSkuUniqueAsync(string sku, int? excludeId = null, CancellationToken ct = default)
    {
        var query = _context.Products.IgnoreQueryFilters()
            .Where(p => p.SKU == sku);
        if (excludeId.HasValue)
            query = query.Where(p => p.Id != excludeId.Value);
        return !await query.AnyAsync(ct);
    }

    // Calls SQL Server Stored Procedure — usp_GetLowStockProducts.
    // Demonstrates DB-side logic for performance-critical reports.
    public async Task<IEnumerable<Product>> GetLowStockProductsAsync(int threshold, CancellationToken ct = default)
    {
        var param = new SqlParameter("@Threshold", threshold);
        return await _context.Products
            .FromSqlRaw("EXEC usp_GetLowStockProducts @Threshold", param)
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public override async Task<Product?> GetByIdAsync(int id, CancellationToken ct = default)
        => await _dbSet.Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Id == id, ct);
}

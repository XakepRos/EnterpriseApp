using AutoMapper;
using EnterpriseApp.Application.DTOs;
using EnterpriseApp.Core.Common;
using EnterpriseApp.Core.Entities;
using EnterpriseApp.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace EnterpriseApp.Application.Services;

// Product service — business logic layer, fully decoupled from infrastructure.
// Single Responsibility: orchestrates product CRUD operations via UoW.
public class ProductService : IProductService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;
    private readonly ILogger<ProductService> _logger;

    public ProductService(IUnitOfWork uow, IMapper mapper, ILogger<ProductService> logger)
    {
        _uow = uow;
        _mapper = mapper;
        _logger = logger;
    }

    public async Task<ApiResponse<ProductDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var product = await _uow.Products.GetByIdAsync(id, ct);
        if (product == null || product.IsDeleted)
            return ApiResponse<ProductDto>.NotFound($"Product with ID {id} not found.");

        return ApiResponse<ProductDto>.Ok(_mapper.Map<ProductDto>(product));
    }

    public async Task<ApiResponse<PagedResponse<ProductDto>>> GetAllAsync(ProductFilterDto filter, CancellationToken ct = default)
    {
        var paged = await _uow.Products.GetProductsWithCategoryAsync(
            filter.PageNumber, filter.PageSize, filter.SearchTerm, filter.CategoryId, ct);

        var result = new PagedResponse<ProductDto>
        {
            Items = _mapper.Map<IEnumerable<ProductDto>>(paged.Items),
            TotalCount = paged.TotalCount,
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize
        };

        return ApiResponse<PagedResponse<ProductDto>>.Ok(result);
    }

    public async Task<ApiResponse<ProductDto>> CreateAsync(CreateProductDto dto, string createdBy, CancellationToken ct = default)
    {
        // Business rule: SKU must be unique
        if (!await _uow.Products.IsSkuUniqueAsync(dto.SKU, null, ct))
            return ApiResponse<ProductDto>.Fail($"SKU '{dto.SKU}' already exists.");

        // Business rule: category must exist
        var category = await _uow.Categories.GetByIdAsync(dto.CategoryId, ct);
        if (category == null)
            return ApiResponse<ProductDto>.Fail($"Category with ID {dto.CategoryId} not found.");

        await _uow.BeginTransactionAsync(ct);
        try
        {
            var product = _mapper.Map<Product>(dto);
            product.CreatedBy = createdBy;

            await _uow.Products.AddAsync(product, ct);
            await _uow.SaveChangesAsync(ct);
            await _uow.CommitTransactionAsync(ct);

            _logger.LogInformation("Product created: {SKU} by {User}", product.SKU, createdBy);

            // Reload with navigation
            var created = await _uow.Products.GetByIdAsync(product.Id, ct);
            return ApiResponse<ProductDto>.Created(_mapper.Map<ProductDto>(created!), "Product created successfully.");
        }
        catch (Exception ex)
        {
            await _uow.RollbackTransactionAsync(ct);
            _logger.LogError(ex, "Error creating product {SKU}", dto.SKU);
            return ApiResponse<ProductDto>.Fail("An error occurred creating the product.", 500);
        }
    }

    public async Task<ApiResponse<ProductDto>> UpdateAsync(int id, UpdateProductDto dto, string updatedBy, CancellationToken ct = default)
    {
        var product = await _uow.Products.GetByIdAsync(id, ct);
        if (product == null || product.IsDeleted)
            return ApiResponse<ProductDto>.NotFound($"Product with ID {id} not found.");

        if (!await _uow.Products.IsSkuUniqueAsync(dto.SKU, id, ct))
            return ApiResponse<ProductDto>.Fail($"SKU '{dto.SKU}' already in use by another product.");

        var category = await _uow.Categories.GetByIdAsync(dto.CategoryId, ct);
        if (category == null)
            return ApiResponse<ProductDto>.Fail($"Category with ID {dto.CategoryId} not found.");

        await _uow.BeginTransactionAsync(ct);
        try
        {
            _mapper.Map(dto, product);
            product.UpdatedBy = updatedBy;
            product.UpdatedAt = DateTime.UtcNow;

            await _uow.Products.UpdateAsync(product, ct);
            await _uow.SaveChangesAsync(ct);
            await _uow.CommitTransactionAsync(ct);

            _logger.LogInformation("Product updated: ID={Id} by {User}", id, updatedBy);

            var updated = await _uow.Products.GetByIdAsync(id, ct);
            return ApiResponse<ProductDto>.Ok(_mapper.Map<ProductDto>(updated!), "Product updated successfully.");
        }
        catch (Exception ex)
        {
            await _uow.RollbackTransactionAsync(ct);
            _logger.LogError(ex, "Error updating product ID={Id}", id);
            return ApiResponse<ProductDto>.Fail("An error occurred updating the product.", 500);
        }
    }

    public async Task<ApiResponse<bool>> DeleteAsync(int id, string deletedBy, CancellationToken ct = default)
    {
        var product = await _uow.Products.GetByIdAsync(id, ct);
        if (product == null || product.IsDeleted)
            return ApiResponse<bool>.NotFound($"Product with ID {id} not found.");

        await _uow.Products.SoftDeleteAsync(id, deletedBy, ct);
        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation("Product soft-deleted: ID={Id} by {User}", id, deletedBy);
        return ApiResponse<bool>.Ok(true, "Product deleted successfully.");
    }

    public async Task<ApiResponse<IEnumerable<ProductDto>>> GetLowStockAsync(int threshold, CancellationToken ct = default)
    {
        var products = await _uow.Products.GetLowStockProductsAsync(threshold, ct);
        return ApiResponse<IEnumerable<ProductDto>>.Ok(_mapper.Map<IEnumerable<ProductDto>>(products));
    }
}

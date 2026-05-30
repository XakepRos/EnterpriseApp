using AutoMapper;
using EnterpriseApp.Application.DTOs;
using EnterpriseApp.Core.Common;
using EnterpriseApp.Core.Entities;
using EnterpriseApp.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace EnterpriseApp.Application.Services;

public class CategoryService : ICategoryService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;
    private readonly ILogger<CategoryService> _logger;

    public CategoryService(IUnitOfWork uow, IMapper mapper, ILogger<CategoryService> logger)
    {
        _uow = uow; _mapper = mapper; _logger = logger;
    }

    public async Task<ApiResponse<IEnumerable<CategoryDto>>> GetAllAsync(CancellationToken ct = default)
    {
        var cats = await _uow.Categories.GetWithProductCountAsync(ct);
        return ApiResponse<IEnumerable<CategoryDto>>.Ok(_mapper.Map<IEnumerable<CategoryDto>>(cats));
    }

    public async Task<ApiResponse<CategoryDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var cat = await _uow.Categories.GetByIdAsync(id, ct);
        if (cat == null || cat.IsDeleted)
            return ApiResponse<CategoryDto>.NotFound();
        return ApiResponse<CategoryDto>.Ok(_mapper.Map<CategoryDto>(cat));
    }

    public async Task<ApiResponse<CategoryDto>> CreateAsync(CreateCategoryDto dto, string createdBy, CancellationToken ct = default)
    {
        var existing = await _uow.Categories.GetByNameAsync(dto.Name, ct);
        if (existing != null)
            return ApiResponse<CategoryDto>.Fail($"Category '{dto.Name}' already exists.");

        var cat = _mapper.Map<Category>(dto);
        cat.CreatedBy = createdBy;
        await _uow.Categories.AddAsync(cat, ct);
        await _uow.SaveChangesAsync(ct);

        return ApiResponse<CategoryDto>.Created(_mapper.Map<CategoryDto>(cat));
    }

    public async Task<ApiResponse<CategoryDto>> UpdateAsync(int id, UpdateCategoryDto dto, string updatedBy, CancellationToken ct = default)
    {
        var cat = await _uow.Categories.GetByIdAsync(id, ct);
        if (cat == null || cat.IsDeleted) return ApiResponse<CategoryDto>.NotFound();

        _mapper.Map(dto, cat);
        cat.UpdatedBy = updatedBy;
        cat.UpdatedAt = DateTime.UtcNow;
        await _uow.Categories.UpdateAsync(cat, ct);
        await _uow.SaveChangesAsync(ct);

        return ApiResponse<CategoryDto>.Ok(_mapper.Map<CategoryDto>(cat));
    }

    public async Task<ApiResponse<bool>> DeleteAsync(int id, string deletedBy, CancellationToken ct = default)
    {
        var cat = await _uow.Categories.GetByIdAsync(id, ct);
        if (cat == null || cat.IsDeleted) return ApiResponse<bool>.NotFound();

        var hasProducts = await _uow.Products.ExistsAsync(p => p.CategoryId == id && !p.IsDeleted, ct);
        if (hasProducts)
            return ApiResponse<bool>.Fail("Cannot delete category with active products. Reassign or delete products first.");

        await _uow.Categories.SoftDeleteAsync(id, deletedBy, ct);
        await _uow.SaveChangesAsync(ct);
        return ApiResponse<bool>.Ok(true, "Category deleted.");
    }
}

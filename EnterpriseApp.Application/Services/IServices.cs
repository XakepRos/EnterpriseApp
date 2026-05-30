using EnterpriseApp.Application.DTOs;
using EnterpriseApp.Core.Common;

namespace EnterpriseApp.Application.Services;

public interface IProductService
{
    Task<ApiResponse<ProductDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ApiResponse<PagedResponse<ProductDto>>> GetAllAsync(ProductFilterDto filter, CancellationToken ct = default);
    Task<ApiResponse<ProductDto>> CreateAsync(CreateProductDto dto, string createdBy, CancellationToken ct = default);
    Task<ApiResponse<ProductDto>> UpdateAsync(int id, UpdateProductDto dto, string updatedBy, CancellationToken ct = default);
    Task<ApiResponse<bool>> DeleteAsync(int id, string deletedBy, CancellationToken ct = default);
    Task<ApiResponse<IEnumerable<ProductDto>>> GetLowStockAsync(int threshold, CancellationToken ct = default);
}

public interface ICategoryService
{
    Task<ApiResponse<IEnumerable<CategoryDto>>> GetAllAsync(CancellationToken ct = default);
    Task<ApiResponse<CategoryDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ApiResponse<CategoryDto>> CreateAsync(CreateCategoryDto dto, string createdBy, CancellationToken ct = default);
    Task<ApiResponse<CategoryDto>> UpdateAsync(int id, UpdateCategoryDto dto, string updatedBy, CancellationToken ct = default);
    Task<ApiResponse<bool>> DeleteAsync(int id, string deletedBy, CancellationToken ct = default);
}

public interface IAuthService
{
    Task<ApiResponse<AuthResponseDto>> RegisterAsync(RegisterDto dto, string ipAddress, CancellationToken ct = default);
    Task<ApiResponse<AuthResponseDto>> LoginAsync(LoginDto dto, string ipAddress, CancellationToken ct = default);
    Task<ApiResponse<AuthResponseDto>> RefreshTokenAsync(string refreshToken, string ipAddress, CancellationToken ct = default);
    Task<ApiResponse<bool>> RevokeTokenAsync(string refreshToken, string ipAddress, CancellationToken ct = default);
    Task<ApiResponse<bool>> ChangePasswordAsync(string userId, ChangePasswordDto dto, CancellationToken ct = default);
}

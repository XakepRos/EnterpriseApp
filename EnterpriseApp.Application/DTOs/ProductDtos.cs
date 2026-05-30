using EnterpriseApp.Core.Enums;

namespace EnterpriseApp.Application.DTOs;

public record ProductDto(
    int Id,
    string Name,
    string Description,
    decimal Price,
    int Stock,
    string SKU,
    int CategoryId,
    string CategoryName,
    ProductStatus Status,
    string? ImageUrl,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);

public record CreateProductDto(
    string Name,
    string Description,
    decimal Price,
    int Stock,
    string SKU,
    int CategoryId,
    ProductStatus Status = ProductStatus.Active,
    string? ImageUrl = null
);

public record UpdateProductDto(
    string Name,
    string Description,
    decimal Price,
    int Stock,
    string SKU,
    int CategoryId,
    ProductStatus Status,
    string? ImageUrl
);

public record ProductFilterDto(
    string? SearchTerm,
    int? CategoryId,
    int PageNumber = 1,
    int PageSize = 10
);

using AutoMapper;
using EnterpriseApp.Application.DTOs;
using EnterpriseApp.Application.Mappings;
using EnterpriseApp.Application.Services;
using EnterpriseApp.Core.Common;
using EnterpriseApp.Core.Entities;
using EnterpriseApp.Core.Interfaces;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace EnterpriseApp.Tests.Application;

public class ProductServiceTests
{
    private readonly Mock<IUnitOfWork> _uowMock = new();
    private readonly Mock<IProductRepository> _productRepoMock = new();
    private readonly Mock<ICategoryRepository> _categoryRepoMock = new();
    private readonly IMapper _mapper;
    private readonly Mock<ILogger<ProductService>> _loggerMock = new();
    private readonly ProductService _sut;

    public ProductServiceTests()
    {
        var config = new MapperConfiguration(c => c.AddProfile<MappingProfile>());
        _mapper = config.CreateMapper();

        _uowMock.Setup(u => u.Products).Returns(_productRepoMock.Object);
        _uowMock.Setup(u => u.Categories).Returns(_categoryRepoMock.Object);

        _sut = new ProductService(_uowMock.Object, _mapper, _loggerMock.Object);
    }


    // GetByIdAsync
    [Fact]
    public async Task GetByIdAsync_ExistingProduct_ReturnsSuccess()
    {
        // Arrange
        var category = new Category { Id = 1, Name = "Electronics" };
        var product = new Product
        {
            Id = 1, Name = "Laptop", SKU = "LAP-001", Price = 999.99m,
            Stock = 10, CategoryId = 1, Category = category
        };
        _productRepoMock.Setup(r => r.GetByIdAsync(1, default)).ReturnsAsync(product);

        // Act
        var result = await _sut.GetByIdAsync(1);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.Name.Should().Be("Laptop");
        result.Data.SKU.Should().Be("LAP-001");
        result.StatusCode.Should().Be(200);
    }

    [Fact]
    public async Task GetByIdAsync_NonExistentProduct_ReturnsNotFound()
    {
        // Arrange
        _productRepoMock.Setup(r => r.GetByIdAsync(99, default)).ReturnsAsync((Product?)null);

        // Act
        var result = await _sut.GetByIdAsync(99);

        // Assert
        result.Success.Should().BeFalse();
        result.StatusCode.Should().Be(404);
        result.Data.Should().BeNull();
    }

    [Fact]
    public async Task GetByIdAsync_SoftDeletedProduct_ReturnsNotFound()
    {
        // Arrange
        var product = new Product { Id = 1, Name = "Deleted", IsDeleted = true };
        _productRepoMock.Setup(r => r.GetByIdAsync(1, default)).ReturnsAsync(product);

        // Act
        var result = await _sut.GetByIdAsync(1);

        // Assert
        result.Success.Should().BeFalse();
        result.StatusCode.Should().Be(404);
    }


    // CreateAsync
    [Fact]
    public async Task CreateAsync_ValidProduct_ReturnsCreated()
    {
        // Arrange
        var dto = new CreateProductDto("Laptop Pro", "A powerful laptop", 1299.99m, 5, "LAP-PRO-001", 1);
        var category = new Category { Id = 1, Name = "Electronics" };

        _productRepoMock.Setup(r => r.IsSkuUniqueAsync(dto.SKU, null, default)).ReturnsAsync(true);
        _categoryRepoMock.Setup(r => r.GetByIdAsync(1, default)).ReturnsAsync(category);
        _productRepoMock.Setup(r => r.AddAsync(It.IsAny<Product>(), default))
            .ReturnsAsync((Product p, CancellationToken _) => p);
        _uowMock.Setup(u => u.SaveChangesAsync(default)).ReturnsAsync(1);

        // Simulate reload after create
        _productRepoMock.Setup(r => r.GetByIdAsync(0, default))
            .ReturnsAsync(new Product { Id = 1, Name = dto.Name, SKU = dto.SKU, Category = category });

        // Act
        var result = await _sut.CreateAsync(dto, "test@user.com");

        // Assert
        result.Success.Should().BeTrue();
        result.StatusCode.Should().Be(201);
        _productRepoMock.Verify(r => r.AddAsync(It.IsAny<Product>(), default), Times.Once);
        _uowMock.Verify(u => u.SaveChangesAsync(default), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_DuplicateSku_ReturnsBadRequest()
    {
        // Arrange
        var dto = new CreateProductDto("Laptop", "Desc", 999m, 5, "DUPLICATE-SKU", 1);
        _productRepoMock.Setup(r => r.IsSkuUniqueAsync(dto.SKU, null, default)).ReturnsAsync(false);

        // Act
        var result = await _sut.CreateAsync(dto, "user@test.com");

        // Assert
        result.Success.Should().BeFalse();
        result.StatusCode.Should().Be(400);
        result.Message.Should().Contain("SKU");
        _productRepoMock.Verify(r => r.AddAsync(It.IsAny<Product>(), default), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_InvalidCategoryId_ReturnsBadRequest()
    {
        // Arrange
        var dto = new CreateProductDto("Laptop", "Desc", 999m, 5, "LAP-999", 99);
        _productRepoMock.Setup(r => r.IsSkuUniqueAsync(dto.SKU, null, default)).ReturnsAsync(true);
        _categoryRepoMock.Setup(r => r.GetByIdAsync(99, default)).ReturnsAsync((Category?)null);

        // Act
        var result = await _sut.CreateAsync(dto, "user@test.com");

        // Assert
        result.Success.Should().BeFalse();
        result.Message.Should().Contain("Category");
    }


    // DeleteAsync
    [Fact]
    public async Task DeleteAsync_ExistingProduct_ReturnsTrueAndSoftDeletes()
    {
        // Arrange
        var product = new Product { Id = 5, Name = "To Delete", IsDeleted = false };
        _productRepoMock.Setup(r => r.GetByIdAsync(5, default)).ReturnsAsync(product);
        _productRepoMock.Setup(r => r.SoftDeleteAsync(5, "admin", default)).Returns(Task.CompletedTask);
        _uowMock.Setup(u => u.SaveChangesAsync(default)).ReturnsAsync(1);

        // Act
        var result = await _sut.DeleteAsync(5, "admin");

        // Assert
        result.Success.Should().BeTrue();
        result.Data.Should().BeTrue();
        _productRepoMock.Verify(r => r.SoftDeleteAsync(5, "admin", default), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_NonExistentProduct_ReturnsNotFound()
    {
        // Arrange
        _productRepoMock.Setup(r => r.GetByIdAsync(999, default)).ReturnsAsync((Product?)null);

        // Act
        var result = await _sut.DeleteAsync(999, "admin");

        // Assert
        result.Success.Should().BeFalse();
        result.StatusCode.Should().Be(404);
    }


    // UpdateAsync
    [Fact]
    public async Task UpdateAsync_ValidUpdate_ReturnsUpdatedProduct()
    {
        // Arrange
        var category = new Category { Id = 1, Name = "Electronics" };
        var existing = new Product { Id = 1, Name = "Old Name", SKU = "OLD-001", CategoryId = 1, Category = category };
        var dto = new UpdateProductDto("New Name", "Desc", 500m, 20, "NEW-001",
            1, Core.Enums.ProductStatus.Active, null);

        _productRepoMock.Setup(r => r.GetByIdAsync(1, default)).ReturnsAsync(existing);
        _productRepoMock.Setup(r => r.IsSkuUniqueAsync("NEW-001", 1, default)).ReturnsAsync(true);
        _categoryRepoMock.Setup(r => r.GetByIdAsync(1, default)).ReturnsAsync(category);
        _uowMock.Setup(u => u.SaveChangesAsync(default)).ReturnsAsync(1);

        // Act
        var result = await _sut.UpdateAsync(1, dto, "admin@test.com");

        // Assert
        result.Success.Should().BeTrue();
        _productRepoMock.Verify(r => r.UpdateAsync(It.IsAny<Product>(), default), Times.Once);
    }
}

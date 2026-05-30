using AutoMapper;
using EnterpriseApp.Application.DTOs;
using EnterpriseApp.Application.Mappings;
using EnterpriseApp.Application.Services;
using EnterpriseApp.Core.Entities;
using EnterpriseApp.Core.Interfaces;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace EnterpriseApp.Tests.Application;

public class CategoryServiceTests
{
    private readonly Mock<IUnitOfWork> _uowMock = new();
    private readonly Mock<ICategoryRepository> _categoryRepoMock = new();
    private readonly Mock<IProductRepository> _productRepoMock = new();
    private readonly IMapper _mapper;
    private readonly Mock<ILogger<CategoryService>> _loggerMock = new();
    private readonly CategoryService _sut;

    public CategoryServiceTests()
    {
        var config = new MapperConfiguration(c => c.AddProfile<MappingProfile>());
        _mapper = config.CreateMapper();

        _uowMock.Setup(u => u.Categories).Returns(_categoryRepoMock.Object);
        _uowMock.Setup(u => u.Products).Returns(_productRepoMock.Object);

        _sut = new CategoryService(_uowMock.Object, _mapper, _loggerMock.Object);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsAllCategories()
    {
        var categories = new List<Category>
        {
            new() { Id = 1, Name = "Electronics", Products = new List<Product>() },
            new() { Id = 2, Name = "Clothing",    Products = new List<Product>() }
        };
        _categoryRepoMock.Setup(r => r.GetWithProductCountAsync(default)).ReturnsAsync(categories);

        var result = await _sut.GetAllAsync();

        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(2);
    }

    [Fact]
    public async Task CreateAsync_DuplicateName_ReturnsBadRequest()
    {
        var dto = new CreateCategoryDto("Electronics", null);
        _categoryRepoMock.Setup(r => r.GetByNameAsync("Electronics", default))
            .ReturnsAsync(new Category { Id = 1, Name = "Electronics" });

        var result = await _sut.CreateAsync(dto, "admin");

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("already exists");
    }

    [Fact]
    public async Task DeleteAsync_WithActiveProducts_ReturnsBadRequest()
    {
        var category = new Category { Id = 1, Name = "Electronics" };
        _categoryRepoMock.Setup(r => r.GetByIdAsync(1, default)).ReturnsAsync(category);
        _productRepoMock.Setup(r => r.ExistsAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Product, bool>>>(), default))
            .ReturnsAsync(true);

        var result = await _sut.DeleteAsync(1, "admin");

        result.Success.Should().BeFalse();
        result.Message.Should().Contain("active products");
    }

    [Fact]
    public async Task DeleteAsync_EmptyCategory_Succeeds()
    {
        var category = new Category { Id = 2, Name = "Empty" };
        _categoryRepoMock.Setup(r => r.GetByIdAsync(2, default)).ReturnsAsync(category);
        _productRepoMock.Setup(r => r.ExistsAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Product, bool>>>(), default))
            .ReturnsAsync(false);
        _categoryRepoMock.Setup(r => r.SoftDeleteAsync(2, "admin", default)).Returns(Task.CompletedTask);
        _uowMock.Setup(u => u.SaveChangesAsync(default)).ReturnsAsync(1);

        var result = await _sut.DeleteAsync(2, "admin");

        result.Success.Should().BeTrue();
    }
}

using EnterpriseApp.Application.DTOs;
using EnterpriseApp.Application.Validators;
using FluentAssertions;
using Xunit;

namespace EnterpriseApp.Tests.Application;

public class ValidatorTests
{

    // RegisterValidator
    private readonly RegisterValidator _registerValidator = new();
    private readonly CreateProductValidator _productValidator = new();

    [Fact]
    public void Register_ValidDto_PassesValidation()
    {
        var dto = new RegisterDto("John", "Doe", "john@test.com", "Password@123!", "Password@123!");
        var result = _registerValidator.Validate(dto);
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("", "Doe", "john@test.com", "Password@123!", "Password@123!")]   // Empty first name
    [InlineData("John", "Doe", "not-an-email", "Password@123!", "Password@123!")] // Bad email
    [InlineData("John", "Doe", "john@test.com", "weak", "weak")]                  // Weak password
    [InlineData("John", "Doe", "john@test.com", "Password@123!", "Different@1!")] // Passwords don't match
    public void Register_InvalidDto_FailsValidation(
        string first, string last, string email, string pass, string confirmPass)
    {
        var dto = new RegisterDto(first, last, email, pass, confirmPass);
        var result = _registerValidator.Validate(dto);
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Register_ShortPassword_FailsWithCorrectMessage()
    {
        var dto = new RegisterDto("John", "Doe", "john@test.com", "Aa1!", "Aa1!");
        var result = _registerValidator.Validate(dto);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("8 characters"));
    }

    [Fact]
    public void Register_PasswordMissingSpecialChar_FailsValidation()
    {
        var dto = new RegisterDto("John", "Doe", "john@test.com", "Password123", "Password123");
        var result = _registerValidator.Validate(dto);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("special character"));
    }

    // CreateProductValidator
    [Fact]
    public void Product_ValidDto_PassesValidation()
    {
        var dto = new CreateProductDto("Laptop", "A great laptop", 999.99m, 10, "LAP-001", 1);
        var result = _productValidator.Validate(dto);
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Product_NegativePrice_FailsValidation()
    {
        var dto = new CreateProductDto("Laptop", "Desc", -1m, 10, "LAP-001", 1);
        var result = _productValidator.Validate(dto);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Price");
    }

    [Fact]
    public void Product_InvalidSkuFormat_FailsValidation()
    {
        var dto = new CreateProductDto("Laptop", "Desc", 999m, 10, "sku with spaces!", 1);
        var result = _productValidator.Validate(dto);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "SKU");
    }

    [Fact]
    public void Product_NegativeStock_FailsValidation()
    {
        var dto = new CreateProductDto("Laptop", "Desc", 999m, -5, "LAP-001", 1);
        var result = _productValidator.Validate(dto);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Stock");
    }

    [Fact]
    public void Product_ZeroCategoryId_FailsValidation()
    {
        var dto = new CreateProductDto("Laptop", "Desc", 999m, 5, "LAP-001", 0);
        var result = _productValidator.Validate(dto);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "CategoryId");
    }

    [Fact]
    public void Product_EmptyName_FailsValidation()
    {
        var dto = new CreateProductDto("", "Desc", 999m, 5, "LAP-001", 1);
        var result = _productValidator.Validate(dto);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Name");
    }
}

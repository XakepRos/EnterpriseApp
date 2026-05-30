using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EnterpriseApp.Application.DTOs;
using FluentAssertions;
using Xunit;

namespace EnterpriseApp.Tests.Integration;

public class AuthControllerIntegrationTests : IClassFixture<EnterpriseAppFactory>
{
    private readonly HttpClient _client;
    private readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

    public AuthControllerIntegrationTests(EnterpriseAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Register_ValidUser_Returns201()
    {
        var dto = new RegisterDto(
            "Integration", "Test",
            $"inttest_{Guid.NewGuid():N}@test.com",
            "IntTest@123!", "IntTest@123!"
        );

        var response = await _client.PostAsJsonAsync("/api/v1/auth/register", dto);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("accessToken");
        content.Should().Contain("refreshToken");
    }

    [Fact]
    public async Task Register_DuplicateEmail_Returns400()
    {
        var email = $"dup_{Guid.NewGuid():N}@test.com";
        var dto = new RegisterDto("Dup", "User", email, "Dup@Test123!", "Dup@Test123!");

        await _client.PostAsJsonAsync("/api/v1/auth/register", dto);
        var response = await _client.PostAsJsonAsync("/api/v1/auth/register", dto);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Login_ValidCredentials_ReturnsTokens()
    {
        // Register first
        var email = $"login_{Guid.NewGuid():N}@test.com";
        var password = "LoginTest@123!";
        var reg = new RegisterDto("Login", "User", email, password, password);
        await _client.PostAsJsonAsync("/api/v1/auth/register", reg);

        // Login
        var loginDto = new LoginDto(email, password);
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", loginDto);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadAsStringAsync();
        var result = JsonDocument.Parse(json).RootElement;
        result.GetProperty("data").GetProperty("accessToken").GetString().Should().NotBeNullOrEmpty();
        result.GetProperty("data").GetProperty("refreshToken").GetString().Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401()
    {
        var loginDto = new LoginDto("testadmin@test.com", "WrongPassword!");
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", loginDto);
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetProducts_WithoutToken_Returns401()
    {
        var response = await _client.GetAsync("/api/v1/products");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetProducts_WithValidToken_Returns200()
    {
        // Login to get token
        var loginDto = new LoginDto("testadmin@test.com", "TestAdmin@123!");
        var loginResponse = await _client.PostAsJsonAsync("/api/v1/auth/login", loginDto);
        var loginJson = await loginResponse.Content.ReadAsStringAsync();
        var loginResult = JsonDocument.Parse(loginJson).RootElement;
        var token = loginResult.GetProperty("data").GetProperty("accessToken").GetString();

        // Use token
        _client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        var response = await _client.GetAsync("/api/v1/products");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task RefreshToken_WithValidToken_ReturnsNewTokens()
    {
        // Login
        var loginDto = new LoginDto("testadmin@test.com", "TestAdmin@123!");
        var loginResponse = await _client.PostAsJsonAsync("/api/v1/auth/login", loginDto);
        var loginJson = await loginResponse.Content.ReadAsStringAsync();
        var loginResult = JsonDocument.Parse(loginJson).RootElement;
        var refreshToken = loginResult.GetProperty("data").GetProperty("refreshToken").GetString();

        // Refresh
        var refreshResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new RefreshTokenRequestDto(refreshToken!));

        refreshResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}

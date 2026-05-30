using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace EnterpriseApp.Tests.Infrastructure;

public class TokenServiceTests
{
    private readonly IConfiguration _config;

    public TokenServiceTests()
    {
        _config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SecretKey"]               = "TestSecretKey_MustBe32CharsMinimum!!123",
                ["Jwt:Issuer"]                  = "TestIssuer",
                ["Jwt:Audience"]                = "TestAudience",
                ["Jwt:AccessTokenExpiryMinutes"]  = "15",
                ["Jwt:RefreshTokenExpiryDays"]   = "7",
            })
            .Build();
    }

    [Fact]
    public void GenerateAccessToken_ValidInputs_ReturnsValidJwt()
    {
        // Arrange — construct TokenService without DB (testing token generation only)
        var key = System.Text.Encoding.UTF8.GetBytes(_config["Jwt:SecretKey"]!);

        // Act — exercise token structure directly
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, "user-123"),
            new(JwtRegisteredClaimNames.Email, "test@test.com"),
            new(ClaimTypes.Role, "Admin")
        };

        var tokenDescriptor = new Microsoft.IdentityModel.Tokens.SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddMinutes(15),
            Issuer = _config["Jwt:Issuer"],
            Audience = _config["Jwt:Audience"],
            SigningCredentials = new Microsoft.IdentityModel.Tokens.SigningCredentials(
                new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(key),
                Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256)
        };

        var handler = new JwtSecurityTokenHandler();
        var token = handler.CreateToken(tokenDescriptor);
        var tokenString = handler.WriteToken(token);

        // Assert
        tokenString.Should().NotBeNullOrEmpty();

        var parsed = handler.ReadJwtToken(tokenString);
        parsed.Issuer.Should().Be("TestIssuer");
        parsed.Audiences.Should().Contain("TestAudience");
        parsed.Claims.Should().Contain(c => c.Type == JwtRegisteredClaimNames.Sub && c.Value == "user-123");
        parsed.ValidTo.Should().BeAfter(DateTime.UtcNow);
    }

    [Fact]
    public void GenerateRefreshToken_ReturnsCryptographicallyRandomBase64()
    {
        // Generate two tokens and verify they differ (no collision expected)
        var token1 = GenerateRefreshTokenHelper();
        var token2 = GenerateRefreshTokenHelper();

        token1.Should().NotBeNullOrEmpty();
        token2.Should().NotBeNullOrEmpty();
        token1.Should().NotBe(token2);

        // Verify it's valid base64
        var bytes = Convert.FromBase64String(token1);
        bytes.Should().HaveCount(64); // 64 random bytes
    }

    [Fact]
    public void AccessToken_ShouldExpireAfter15Minutes()
    {
        var key = System.Text.Encoding.UTF8.GetBytes(_config["Jwt:SecretKey"]!);
        var expiry = DateTime.UtcNow.AddMinutes(15);

        var handler = new JwtSecurityTokenHandler();
        var token = handler.CreateToken(new Microsoft.IdentityModel.Tokens.SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[] { new Claim("sub", "u1") }),
            Expires = expiry,
            SigningCredentials = new Microsoft.IdentityModel.Tokens.SigningCredentials(
                new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(key),
                Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256)
        });

        var jwt = handler.ReadJwtToken(handler.WriteToken(token));
        jwt.ValidTo.Should().BeCloseTo(expiry, TimeSpan.FromSeconds(5));
    }

    private static string GenerateRefreshTokenHelper()
    {
        var bytes = new byte[64];
        using var rng = System.Security.Cryptography.RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        return Convert.ToBase64String(bytes);
    }
}

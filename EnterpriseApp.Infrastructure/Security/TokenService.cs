using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using EnterpriseApp.Core.Entities;
using EnterpriseApp.Core.Interfaces;
using EnterpriseApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace EnterpriseApp.Infrastructure.Security;


// Enterprise JWT service with secure refresh token rotation.
// Implements token reuse detection and family invalidation.

public class TokenService : ITokenService
{
    private readonly IConfiguration _config;
    private readonly ApplicationDbContext _context;
    private readonly ILogger<TokenService> _logger;

    private string SecretKey => _config["Jwt:SecretKey"]!;
    private string Issuer => _config["Jwt:Issuer"]!;
    private string Audience => _config["Jwt:Audience"]!;
    private int AccessTokenMinutes => int.Parse(_config["Jwt:AccessTokenExpiryMinutes"] ?? "15");
    private int RefreshTokenDays => int.Parse(_config["Jwt:RefreshTokenExpiryDays"] ?? "7");

    public TokenService(IConfiguration config, ApplicationDbContext context, ILogger<TokenService> logger)
    {
        _config = config;
        _context = context;
        _logger = logger;
    }

    public string GenerateAccessToken(string userId, string email, IList<string> roles)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SecretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId),
            new(JwtRegisteredClaimNames.Email, email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Iat,
                DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(),
                ClaimValueTypes.Integer64),
            new(ClaimTypes.NameIdentifier, userId),
        };

        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));

        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddMinutes(AccessTokenMinutes),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    // Cryptographically secure refresh token using RNG.
    public string GenerateRefreshToken()
    {
        var randomBytes = new byte[64];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomBytes);
        return Convert.ToBase64String(randomBytes);
    }


    // Refresh token rotation with reuse detection.
    // If a revoked token is presented, the entire token family is invalidated
    // (descendent tokens), protecting against token theft scenarios.
    public async Task<TokenResult> RefreshTokenAsync(string refreshToken, string ipAddress, CancellationToken ct = default)
    {
        var token = await _context.RefreshTokens
            .Include(r => r.ApplicationUser)
                .ThenInclude(u => u.RefreshTokens)
            .FirstOrDefaultAsync(r => r.Token == refreshToken, ct);

        if (token == null)
            throw new UnauthorizedAccessException("Invalid refresh token.");

        // Detect reuse of a revoked token — possible token theft
        if (token.IsRevoked)
        {
            _logger.LogWarning("Revoked token reuse detected for user {UserId}. Revoking all tokens.", token.ApplicationUserId);
            await RevokeDescendantTokensAsync(token, ipAddress, "Attempted reuse of revoked ancestor token", ct);
            await _context.SaveChangesAsync(ct);
            throw new UnauthorizedAccessException("Token reuse detected. All sessions invalidated.");
        }

        if (!token.IsActive)
            throw new UnauthorizedAccessException("Refresh token is expired.");

        // Rotate: revoke old, issue new
        var newRefreshTokenValue = GenerateRefreshToken();
        token.RevokedAt = DateTime.UtcNow;
        token.RevokedByIp = ipAddress;
        token.ReplacedByToken = newRefreshTokenValue;
        token.ReasonRevoked = "Replaced by new token";

        var user = token.ApplicationUser;
        var roles = await GetUserRolesAsync(user.Id, ct);

        var newRefreshToken = new RefreshToken
        {
            Token = newRefreshTokenValue,
            ExpiresAt = DateTime.UtcNow.AddDays(RefreshTokenDays),
            CreatedByIp = ipAddress,
            ApplicationUserId = user.Id
        };

        _context.RefreshTokens.Add(newRefreshToken);
        RemoveOldRefreshTokens(user);
        await _context.SaveChangesAsync(ct);

        var newAccessToken = GenerateAccessToken(user.Id, user.Email!, roles);

        return new TokenResult(
            newAccessToken,
            newRefreshTokenValue,
            DateTime.UtcNow.AddMinutes(AccessTokenMinutes),
            newRefreshToken.ExpiresAt
        );
    }

    public async Task RevokeTokenAsync(string refreshToken, string ipAddress, string reason, CancellationToken ct = default)
    {
        var token = await _context.RefreshTokens
            .FirstOrDefaultAsync(r => r.Token == refreshToken, ct);

        if (token == null || !token.IsActive)
            throw new InvalidOperationException("Token not found or already inactive.");

        token.RevokedAt = DateTime.UtcNow;
        token.RevokedByIp = ipAddress;
        token.ReasonRevoked = reason;
        await _context.SaveChangesAsync(ct);
    }

    public async Task RevokeAllUserTokensAsync(string userId, string ipAddress, CancellationToken ct = default)
    {
        var tokens = await _context.RefreshTokens
            .Where(r => r.ApplicationUserId == userId && r.RevokedAt == null)
            .ToListAsync(ct);

        foreach (var token in tokens)
        {
            token.RevokedAt = DateTime.UtcNow;
            token.RevokedByIp = ipAddress;
            token.ReasonRevoked = "All sessions revoked";
        }

        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("All tokens revoked for user {UserId}", userId);
    }

    private async Task RevokeDescendantTokensAsync(RefreshToken token, string ipAddress, string reason, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(token.ReplacedByToken)) return;

        var childToken = await _context.RefreshTokens
            .FirstOrDefaultAsync(r => r.Token == token.ReplacedByToken, ct);

        if (childToken?.IsActive == true)
        {
            childToken.RevokedAt = DateTime.UtcNow;
            childToken.RevokedByIp = ipAddress;
            childToken.ReasonRevoked = reason;
            await RevokeDescendantTokensAsync(childToken, ipAddress, reason, ct);
        }
    }

    // Remove refresh tokens older than 2x expiry — keeps DB clean.
    private static void RemoveOldRefreshTokens(ApplicationUser user)
    {
        var cutoff = DateTime.UtcNow.AddDays(-14);
        var old = user.RefreshTokens
            .Where(t => !t.IsActive && t.CreatedAt <= cutoff)
            .ToList();
        foreach (var t in old)
            user.RefreshTokens.Remove(t);
    }

    private async Task<List<string>> GetUserRolesAsync(string userId, CancellationToken ct)
    {
        // Query identity user roles via junction table
        var roleIds = await _context.UserRoles
            .Where(ur => ur.UserId == userId)
            .Select(ur => ur.RoleId)
            .ToListAsync(ct);

        return await _context.Roles
            .Where(r => roleIds.Contains(r.Id))
            .Select(r => r.Name!)
            .ToListAsync(ct);
    }
}

using EnterpriseApp.Application.DTOs;
using EnterpriseApp.Core.Common;
using EnterpriseApp.Core.Entities;
using EnterpriseApp.Core.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace EnterpriseApp.Application.Services;

// Auth service handling registration, login, and secure JWT rotation.
// Uses Identity for password hashing and role management.
public class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITokenService _tokenService;
    private readonly ILogger<AuthService> _logger;

    public AuthService(UserManager<ApplicationUser> userManager, ITokenService tokenService, ILogger<AuthService> logger)
    {
        _userManager = userManager;
        _tokenService = tokenService;
        _logger = logger;
    }

    public async Task<ApiResponse<AuthResponseDto>> RegisterAsync(RegisterDto dto, string ipAddress, CancellationToken ct = default)
    {
        var existingUser = await _userManager.FindByEmailAsync(dto.Email);
        if (existingUser != null)
            return ApiResponse<AuthResponseDto>.Fail("Email is already registered.");

        var user = new ApplicationUser
        {
            FirstName = dto.FirstName,
            LastName = dto.LastName,
            Email = dto.Email,
            UserName = dto.Email,
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };

        var result = await _userManager.CreateAsync(user, dto.Password);
        if (!result.Succeeded)
        {
            var errors = result.Errors.Select(e => e.Description).ToList();
            return ApiResponse<AuthResponseDto>.Fail("Registration failed.", errors: errors);
        }

        await _userManager.AddToRoleAsync(user, "User");
        _logger.LogInformation("New user registered: {Email}", user.Email);

        return await BuildAuthResponseAsync(user, ipAddress);
    }

    public async Task<ApiResponse<AuthResponseDto>> LoginAsync(LoginDto dto, string ipAddress, CancellationToken ct = default)
    {
        var user = await _userManager.FindByEmailAsync(dto.Email);
        if (user == null || !user.IsActive)
            return ApiResponse<AuthResponseDto>.Unauthorized("Invalid credentials.");

        if (!await _userManager.CheckPasswordAsync(user, dto.Password))
        {
            _logger.LogWarning("Failed login attempt for {Email} from {IP}", dto.Email, ipAddress);
            await _userManager.AccessFailedAsync(user);
            return ApiResponse<AuthResponseDto>.Unauthorized("Invalid credentials.");
        }

        await _userManager.ResetAccessFailedCountAsync(user);
        user.LastLoginAt = DateTime.UtcNow;
        await _userManager.UpdateAsync(user);

        _logger.LogInformation("User logged in: {Email} from {IP}", user.Email, ipAddress);
        return await BuildAuthResponseAsync(user, ipAddress);
    }

    public async Task<ApiResponse<AuthResponseDto>> RefreshTokenAsync(string refreshToken, string ipAddress, CancellationToken ct = default)
    {
        try
        {
            var tokenResult = await _tokenService.RefreshTokenAsync(refreshToken, ipAddress, ct);
            // We need to get user for the response — token service returns new tokens
            // Return the refreshed token response
            return ApiResponse<AuthResponseDto>.Ok(new AuthResponseDto(
                "", "", "", new List<string>(),
                tokenResult.AccessToken,
                tokenResult.RefreshToken,
                tokenResult.AccessTokenExpiry,
                tokenResult.RefreshTokenExpiry
            ));
        }
        catch (UnauthorizedAccessException ex)
        {
            return ApiResponse<AuthResponseDto>.Unauthorized(ex.Message);
        }
    }

    public async Task<ApiResponse<bool>> RevokeTokenAsync(string refreshToken, string ipAddress, CancellationToken ct = default)
    {
        try
        {
            await _tokenService.RevokeTokenAsync(refreshToken, ipAddress, "User logout", ct);
            return ApiResponse<bool>.Ok(true, "Token revoked successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error revoking token");
            return ApiResponse<bool>.Fail("Failed to revoke token.");
        }
    }

    public async Task<ApiResponse<bool>> ChangePasswordAsync(string userId, ChangePasswordDto dto, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return ApiResponse<bool>.NotFound("User not found.");

        var result = await _userManager.ChangePasswordAsync(user, dto.CurrentPassword, dto.NewPassword);
        if (!result.Succeeded)
            return ApiResponse<bool>.Fail("Password change failed.", errors: result.Errors.Select(e => e.Description).ToList());

        // Revoke all refresh tokens on password change — security best practice
        await _tokenService.RevokeAllUserTokensAsync(userId, "system", ct);
        return ApiResponse<bool>.Ok(true, "Password changed. Please login again.");
    }

    private async Task<ApiResponse<AuthResponseDto>> BuildAuthResponseAsync(ApplicationUser user, string ipAddress)
    {
        var roles = await _userManager.GetRolesAsync(user);
        var accessToken = _tokenService.GenerateAccessToken(user.Id, user.Email!, roles);
        var refreshToken = _tokenService.GenerateRefreshToken();

        return ApiResponse<AuthResponseDto>.Ok(new AuthResponseDto(
            user.Id, user.Email!, user.FullName, roles,
            accessToken, refreshToken,
            DateTime.UtcNow.AddMinutes(15),
            DateTime.UtcNow.AddDays(7)
        ));
    }
}

using EnterpriseApp.Application.DTOs;
using EnterpriseApp.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EnterpriseApp.API.Controllers;

// Authentication endpoints: register, login, refresh, revoke.
[Tags("Authentication")]
public class AuthController : BaseApiController
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    // Register a new user account.
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(AuthResponseDto), 201)]
    [ProducesResponseType(400)]
    public async Task<IActionResult> Register([FromBody] RegisterDto dto, CancellationToken ct)
    {
        var result = await _authService.RegisterAsync(dto, RequestIpAddress, ct);
        return result.Success ? StatusCode(201, result) : BadRequest(result);
    }

    // Login and receive JWT access + refresh tokens.
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(AuthResponseDto), 200)]
    [ProducesResponseType(401)]
    public async Task<IActionResult> Login([FromBody] LoginDto dto, CancellationToken ct)
    {
        var result = await _authService.LoginAsync(dto, RequestIpAddress, ct);
        return result.Success ? Ok(result) : Unauthorized(result);
    }

    // Exchange a refresh token for a new access + refresh token pair.
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponseDto), 200)]
    [ProducesResponseType(401)]
    public async Task<IActionResult> Refresh([FromBody] RefreshTokenRequestDto dto, CancellationToken ct)
    {
        var result = await _authService.RefreshTokenAsync(dto.RefreshToken, RequestIpAddress, ct);
        return result.Success ? Ok(result) : Unauthorized(result);
    }

    // Revoke a refresh token (logout).
    [HttpPost("revoke")]
    [Authorize]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    public async Task<IActionResult> Revoke([FromBody] RevokeTokenRequestDto dto, CancellationToken ct)
    {
        var result = await _authService.RevokeTokenAsync(dto.RefreshToken, RequestIpAddress, ct);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    // Change password for the currently authenticated user.
    [HttpPost("change-password")]
    [Authorize]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto dto, CancellationToken ct)
    {
        var result = await _authService.ChangePasswordAsync(CurrentUserId, dto, ct);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    // Returns the current user's identity claims (debug/verify).
    [HttpGet("me")]
    [Authorize]
    public IActionResult Me() => Ok(new
    {
        UserId = CurrentUserId,
        Email = CurrentUserEmail,
        Roles = User.Claims
            .Where(c => c.Type == System.Security.Claims.ClaimTypes.Role)
            .Select(c => c.Value)
    });
}

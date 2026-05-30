namespace EnterpriseApp.Application.DTOs;

public record RegisterDto(
    string FirstName,
    string LastName,
    string Email,
    string Password,
    string ConfirmPassword
);

public record LoginDto(
    string Email,
    string Password
);

public record AuthResponseDto(
    string UserId,
    string Email,
    string FullName,
    IList<string> Roles,
    string AccessToken,
    string RefreshToken,
    DateTime AccessTokenExpiry,
    DateTime RefreshTokenExpiry
);

public record RefreshTokenRequestDto(string RefreshToken);

public record RevokeTokenRequestDto(string RefreshToken);

public record ChangePasswordDto(
    string CurrentPassword,
    string NewPassword,
    string ConfirmNewPassword
);

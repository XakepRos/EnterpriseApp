using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace EnterpriseApp.Core.Interfaces;


// Abstracts current user identity from HttpContext.
// Allows services to access user info without depending on IHttpContextAccessor directly.
public interface ICurrentUserService
{
    string? UserId { get; }
    string? Email { get; }
    IEnumerable<string> Roles { get; }
    bool IsAuthenticated { get; }
    bool IsInRole(string role);
}

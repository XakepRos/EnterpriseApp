using System.Security.Claims;
using EnterpriseApp.Core.Interfaces;
using Microsoft.AspNetCore.Http;

namespace EnterpriseApp.Infrastructure.Identity;


// HTTP-context-aware current user service.
// Registered as Scoped — one instance per request.

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
        => _httpContextAccessor = httpContextAccessor;

    public string? UserId => User?.FindFirstValue(ClaimTypes.NameIdentifier);
    public string? Email  => User?.FindFirstValue(ClaimTypes.Email);

    public IEnumerable<string> Roles =>
        User?.Claims
            .Where(c => c.Type == ClaimTypes.Role)
            .Select(c => c.Value)
        ?? Enumerable.Empty<string>();

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;
    public bool IsInRole(string role) => User?.IsInRole(role) ?? false;
}

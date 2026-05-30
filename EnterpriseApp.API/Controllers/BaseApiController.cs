using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseApp.API.Controllers;


// Abstract base controller — shared auth helpers, IP extraction, user identity.
// OOP inheritance: all API controllers extend this.

[ApiController]
[Route("api/v1/[controller]")]
[Produces("application/json")]
public abstract class BaseApiController : ControllerBase
{
    protected string CurrentUserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";

    protected string CurrentUserEmail =>
        User.FindFirstValue(ClaimTypes.Email) ?? "anonymous";

    protected string RequestIpAddress =>
        HttpContext.Connection.RemoteIpAddress?.MapToIPv4()?.ToString()
        ?? HttpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault()
        ?? "unknown";
}

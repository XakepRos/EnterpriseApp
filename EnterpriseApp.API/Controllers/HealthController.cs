using EnterpriseApp.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseApp.API.Controllers;

[Tags("Health")]
[AllowAnonymous]
public class HealthController : BaseApiController
{
    private readonly ApplicationDbContext _context;

    public HealthController(ApplicationDbContext context) => _context = context;

    [HttpGet("/health")]
    public async Task<IActionResult> Health()
    {
        try
        {
            await _context.Database.CanConnectAsync();
            return Ok(new { Status = "Healthy", Database = "Connected", Timestamp = DateTime.UtcNow });
        }
        catch (Exception ex)
        {
            return StatusCode(503, new { Status = "Unhealthy", Database = ex.Message });
        }
    }
}

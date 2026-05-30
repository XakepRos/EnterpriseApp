using EnterpriseApp.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseApp.API.Controllers;


// Audit log endpoint — Admin-only compliance and traceability.
// Demonstrates direct SP invocation from controller for reporting.
[Tags("Audit")]
[Authorize(Roles = "Admin")]
public class AuditController : BaseApiController
{
    private readonly ApplicationDbContext _context;

    public AuditController(ApplicationDbContext context) => _context = context;

    // Get all audit logs (paginated), Admin only.
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? tableName = null,
        [FromQuery] string? action = null,
        CancellationToken ct = default)
    {
        var query = _context.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(tableName))
            query = query.Where(a => a.TableName == tableName);

        if (!string.IsNullOrWhiteSpace(action))
            query = query.Where(a => a.Action == action.ToUpper());

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(a => a.ChangedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return Ok(new
        {
            Items = items,
            TotalCount = total,
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalPages = (int)Math.Ceiling((double)total / pageSize)
        });
    }

    // Get audit trail for a specific user.
    [HttpGet("user/{email}")]
    public async Task<IActionResult> GetByUser(string email,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        CancellationToken ct = default)
    {
        var query = _context.AuditLogs
            .AsNoTracking()
            .Where(a => a.ChangedBy == email);

        if (fromDate.HasValue) query = query.Where(a => a.ChangedAt >= fromDate.Value);
        if (toDate.HasValue)   query = query.Where(a => a.ChangedAt <= toDate.Value);

        var logs = await query.OrderByDescending(a => a.ChangedAt).ToListAsync(ct);
        return Ok(new { Success = true, Data = logs, Count = logs.Count });
    }

    // Summary statistics for the audit dashboard.
    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary(CancellationToken ct)
    {
        var summary = await _context.AuditLogs
            .AsNoTracking()
            .GroupBy(a => new { a.TableName, a.Action })
            .Select(g => new
            {
                g.Key.TableName,
                g.Key.Action,
                Count = g.Count(),
                LastOccurred = g.Max(a => a.ChangedAt)
            })
            .OrderBy(x => x.TableName)
            .ToListAsync(ct);

        return Ok(new { Success = true, Data = summary });
    }
}

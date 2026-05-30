namespace EnterpriseApp.Core.Entities;

//Audit log for all DB mutations — enterprise compliance.
public class AuditLog
{
    public int Id { get; set; }
    public string TableName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty; // INSERT, UPDATE, DELETE
    public string? RecordId { get; set; }
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public string? ChangedBy { get; set; }
    public string? IpAddress { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}

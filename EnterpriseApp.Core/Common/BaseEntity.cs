namespace EnterpriseApp.Core.Common;


// Abstract base entity enforcing audit fields across all domain entities.
// Adheres to DRY and OOP inheritance principles.

public abstract class BaseEntity
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public string CreatedBy { get; set; } = "system";
    public string? UpdatedBy { get; set; }
    public bool IsDeleted { get; set; } = false; // Soft delete
    //public byte[] RowVersion { get; set; } = Array.Empty<byte>(); // Optimistic concurrency
}

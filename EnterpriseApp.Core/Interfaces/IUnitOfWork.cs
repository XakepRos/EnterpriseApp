namespace EnterpriseApp.Core.Interfaces;


// Unit of Work pattern — coordinates multiple repo transactions atomically.
// Ensures all-or-nothing DB operations across aggregate roots.
public interface IUnitOfWork : IDisposable
{
    IProductRepository Products { get; }
    ICategoryRepository Categories { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);
    Task BeginTransactionAsync(CancellationToken ct = default);
    Task CommitTransactionAsync(CancellationToken ct = default);
    Task RollbackTransactionAsync(CancellationToken ct = default);
}

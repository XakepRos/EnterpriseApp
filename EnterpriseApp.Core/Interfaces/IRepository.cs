using System.Linq.Expressions;
using EnterpriseApp.Core.Common;

namespace EnterpriseApp.Core.Interfaces;


// Generic repository contract — ISP & DIP compliant.
// All repos program to this abstraction, not concretions.

public interface IRepository<T> where T : BaseEntity
{
    Task<T?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<IEnumerable<T>> GetAllAsync(CancellationToken ct = default);
    Task<PagedResponse<T>> GetPagedAsync(int pageNumber, int pageSize, CancellationToken ct = default);
    Task<IEnumerable<T>> FindAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);
    Task<T> AddAsync(T entity, CancellationToken ct = default);
    Task UpdateAsync(T entity, CancellationToken ct = default);
    Task SoftDeleteAsync(int id, string deletedBy, CancellationToken ct = default);
    Task HardDeleteAsync(int id, CancellationToken ct = default);
    Task<bool> ExistsAsync(Expression<Func<T, bool>> predicate, CancellationToken ct = default);
    Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default);
}

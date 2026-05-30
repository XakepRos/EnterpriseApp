using EnterpriseApp.Core.Common;
using EnterpriseApp.Core.Entities;

namespace EnterpriseApp.Core.Interfaces;

public interface ICategoryRepository : IRepository<Category>
{
    Task<Category?> GetByNameAsync(string name, CancellationToken ct = default);
    Task<IEnumerable<Category>> GetWithProductCountAsync(CancellationToken ct = default);
}

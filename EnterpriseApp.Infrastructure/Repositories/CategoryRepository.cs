using EnterpriseApp.Core.Entities;
using EnterpriseApp.Core.Interfaces;
using EnterpriseApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseApp.Infrastructure.Repositories;

public class CategoryRepository : BaseRepository<Category>, ICategoryRepository
{
    public CategoryRepository(ApplicationDbContext context) : base(context) { }

    public async Task<Category?> GetByNameAsync(string name, CancellationToken ct = default)
        => await _dbSet.FirstOrDefaultAsync(c => c.Name == name, ct);

    public async Task<IEnumerable<Category>> GetWithProductCountAsync(CancellationToken ct = default)
        => await _dbSet.AsNoTracking()
            .Include(c => c.Products.Where(p => !p.IsDeleted))
            .OrderBy(c => c.Name)
            .ToListAsync(ct);
}

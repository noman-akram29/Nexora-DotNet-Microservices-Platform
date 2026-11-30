using CommonService.Specifications;
using Microsoft.EntityFrameworkCore;

namespace CommonService.Repository;

/// <summary>
/// Implement GenericRepository — All specific Repositories (OrderRepository, CustomerRepository...) will inherit from this class to have CRUD + Specification ready without having to rewrite.
/// </summary>
public class GenericRepository<TContext, T> : IGenericRepository<T>
    where TContext : DbContext
    where T : class
{
    protected readonly TContext _context;
    protected readonly DbSet<T> _dbSet;

    public GenericRepository(TContext context)
    {
        _context = context;
        _dbSet = context.Set<T>();
    }

    // ---- CRUD cơ bản ----
    public async Task<T?> GetByIdAsync(Guid id)
        => await _dbSet.FindAsync(id);

    public async Task<IEnumerable<T>> GetAllAsync(CancellationToken cancellationToken = default)
        => await _dbSet.AsNoTracking().ToListAsync(cancellationToken);

    public async Task AddAsync(T entity, CancellationToken cancellationToken = default)
        => await _dbSet.AddAsync(entity, cancellationToken);

    public void Update(T entity)
        => _dbSet.Update(entity);

    public void Delete(T entity)
        => _dbSet.Remove(entity);

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        => await _context.SaveChangesAsync(cancellationToken);

    // ---- Specification Pattern ----
    public async Task<T?> GetEntityWithSpec(ISpecification<T> spec, CancellationToken cancellationToken = default)
    {
        var query = SpecificationEvaluator<T>.GetQuery(_dbSet.AsNoTracking(), spec);
        return await query.FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<T>> ListAsync(ISpecification<T> spec, CancellationToken cancellationToken = default)
    {
        var query = SpecificationEvaluator<T>.GetQuery(_dbSet.AsNoTracking(), spec);
        return await query.ToListAsync(cancellationToken);
    }

    public async Task<int> CountAsync(ISpecification<T> spec, CancellationToken cancellationToken = default)
    {
       // Count only needs Criteria (WHERE), no Paging/OrderBy needed
        var query = _dbSet.AsNoTracking().AsQueryable();
        if (spec.Criteria != null)
        {
            query = query.Where(spec.Criteria);
        }
        return await query.CountAsync(cancellationToken);
    }
}

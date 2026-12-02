using CommonService.Specifications;

namespace CommonService.Repository;

/// <summary>
/// Generic Repository Interface — Inherit from this interface so that
/// all Services have available basic CRUD operations + Specification.
/// </summary>
public interface IGenericRepository<T> where T : class
{
   // ---- Basic CRUD ----
    Task<T?> GetByIdAsync(Guid id);
    Task<IEnumerable<T>> GetAllAsync(CancellationToken cancellationToken = default);
    Task AddAsync(T entity, CancellationToken cancellationToken = default);
    void Update(T entity);
    void Delete(T entity);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    // ---- Specification Pattern ----
    /// <summary>Get a single entity according to the Specification</summary>
    Task<T?> GetEntityWithSpec(ISpecification<T> spec, CancellationToken cancellationToken = default);

    /// <summary>Get the list of entities according to Specification (with filter, sort, paging)</summary>
    Task<IReadOnlyList<T>> ListAsync(ISpecification<T> spec, CancellationToken cancellationToken = default);

    /// <summary>Count the total number of records according to Specification (to calculate total pages)</summary>
    Task<int> CountAsync(ISpecification<T> spec, CancellationToken cancellationToken = default);
}

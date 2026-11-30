using CommonService.Repository;
using ProductService.Models;

namespace ProductService.Repository.Interface;

/// <summary>
/// Inherit IGenericRepository to have CRUD + Specification.
/// </summary>
public interface ICategoryRepository : IGenericRepository<Category>
{
    /// <summary>Check if the category name already exists (including soft-deleted ones)</summary>
    Task<bool> NameExistsAsync(string name, Guid? excludeId = null);
}

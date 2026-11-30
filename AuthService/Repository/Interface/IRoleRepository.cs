using CommonService.Repository;
using AuthService.Models;

namespace AuthService.Repository.Interface;

/// <summary>
/// Inherits from IGenericRepository to provide CRUD operations + Specification.
/// Roles are primarily read (GetAll, GetById) and are rarely created, updated, or deleted at runtime.
/// </summary>
public interface IRoleRepository : IGenericRepository<Role>
{
    /// <summary>Find a Role by name (unique).</summary>
    Task<Role?> GetByNameAsync(string name);

    /// <summary>Get a Role along with its associated Permissions.</summary>
    Task<Role?> GetWithPermissionsAsync(Guid roleId);

    /// <summary>Get all active Roles — only Id + Name, for dropdown/select purposes.</summary>
    Task<List<Role>> GetAllDropdownAsync();

    /// <summary>
    /// Get the email addresses of all users assigned to this Role.
    /// Used to invalidate Redis permission caches when the Role's permissions change.
    /// </summary>
    Task<List<string>> GetUserEmailsByRoleIdAsync(Guid roleId);
}
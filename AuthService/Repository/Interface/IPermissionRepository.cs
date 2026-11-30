using CommonService.Repository;
using AuthService.Models;

namespace AuthService.Repository.Interface;

/// <summary>
/// Inherits from IGenericRepository to provide CRUD operations + Specification.
/// Permissions are managed statically (seed data) and rarely change at runtime.
/// </summary>
public interface IPermissionRepository : IGenericRepository<Permission>
{
    /// <summary>Find a Permission by ApiPath + Method (unique composite key).</summary>
    Task<Permission?> GetByPathAndMethodAsync(string apiPath, string method);

    /// <summary>Get a list of Permissions by multiple IDs without tracking (used when assigning them to another entity).</summary>
    Task<List<Permission>> GetPermissionsByIdsAsync(IEnumerable<Guid> ids);

    /// <summary>Get all Permissions by Module.</summary>
    Task<IEnumerable<Permission>> GetByModuleAsync(string module);

    /// <summary>Get all Permissions for dropdowns (without pagination).</summary>
    Task<IEnumerable<Permission>> GetAllDropdownAsync();

    /// <summary>Get email addresses of users assigned to this permission through their roles.</summary>
    Task<List<string>> GetUserEmailsByPermissionIdAsync(Guid permissionId);
}
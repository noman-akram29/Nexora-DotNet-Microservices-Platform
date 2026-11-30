using CommonService.Repository;
using AuthService.Models;

namespace AuthService.Repository.Interface;

/// <summary>
/// Inherits from IGenericRepository to provide CRUD operations + Specification.
/// Adds AppUser-specific methods: find by email and refresh token.
/// </summary>
public interface IAppUserRepository : IGenericRepository<AppUser>
{
    /// <summary>Find a user by email (including Role + Permissions).</summary>
    Task<AppUser?> GetByEmailAsync(string email);

    /// <summary>Find a user by refresh token to verify it during JWT refresh.</summary>
    Task<AppUser?> GetByRefreshTokenAsync(string refreshToken);

    /// <summary>Check whether the email already exists.</summary>
    Task<bool> EmailExistsAsync(string email);

    /// <summary>Check whether the username already exists.</summary>
    Task<bool> UsernameExistsAsync(string username);
}
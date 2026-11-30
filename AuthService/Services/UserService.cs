using AuthService.Models;
using AuthService.Models.Request;
using AuthService.Models.Response;
using AuthService.Repository.Interface;
using AuthService.Services.Interface;
using AuthService.Specifications;
using CommonService.Common;
using CommonService.Exceptions;
using CommonService.Caching;
using BC = BCrypt.Net.BCrypt;

namespace AuthService.Services;

public class UserService : IUserService
{
    private readonly IAppUserRepository _userRepo;
    private readonly IRoleRepository _roleRepo;
    private readonly IPermissionCacheService _permissionCache;

    public UserService(IAppUserRepository userRepo, IRoleRepository roleRepo, IPermissionCacheService permissionCache)
    {
        _userRepo = userRepo;
        _roleRepo = roleRepo;
        _permissionCache = permissionCache;
    }

    // ── GET ALL ──────────────────────────────────────────────────────────────

    public async Task<ResultPaginationDto<UserResponse>> GetAllUsersAsync(UserFilterRequest filter)
    {
        var spec = new UserFilterSpec(
            filter.SearchTerm, filter.IsActive, filter.RoleId,
            filter.SortBy, filter.IsDescending,
            filter.PageNumber, filter.PageSize);

        var countSpec = new UserFilterCountSpec(filter.SearchTerm, filter.IsActive, filter.RoleId);

        var users = await _userRepo.ListAsync(spec);
        var totalCount = await _userRepo.CountAsync(countSpec);

        return new ResultPaginationDto<UserResponse>(
            users.Select(MapToResponse).ToList(),
            filter.PageNumber, filter.PageSize, totalCount);
    }

    // ── GET BY ID ────────────────────────────────────────────────────────────

    public async Task<UserResponse> GetUserByIdAsync(Guid id)
    {
        var user = await _userRepo.GetEntityWithSpec(new UserByIdSpec(id))
            ?? throw new NotFoundException($"User not found with ID: {id}");

        return MapToResponse(user);
    }

    // ── CREATE ───────────────────────────────────────────────────────────────

    public async Task<UserResponse> CreateUserAsync(CreateUserRequest request)
    {
        if (await _userRepo.EmailExistsAsync(request.Email))
            throw new BadRequestException($"Email '{request.Email}' already exists.");

        if (await _userRepo.UsernameExistsAsync(request.Username))
            throw new BadRequestException($"Username '{request.Username}' already exists.");

        if (request.RoleId.HasValue)
        {
            var roleExists = await _roleRepo.GetEntityWithSpec(new RoleByIdSpec(request.RoleId.Value));
            if (roleExists is null)
                throw new BadRequestException($"Role ID '{request.RoleId}' does not exist.");
        }

        var user = new AppUser
        {
            Username = request.Username,
            Email = request.Email,
            PasswordHash = BC.HashPassword(request.Password),
            RoleId = request.RoleId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };

        await _userRepo.AddAsync(user);
        await _userRepo.SaveChangesAsync();

        // Reload to get full role information
        return await GetUserByIdAsync(user.Id);
    }

    // ── UPDATE ───────────────────────────────────────────────────────────────

    public async Task<UserResponse> UpdateUserAsync(Guid id, UpdateUserRequest request)
    {
        var user = await _userRepo.GetEntityWithSpec(new UserByIdSpec(id))
            ?? throw new NotFoundException($"User not found with ID: {id}");

        // Check for duplicate email (excluding this user)
        if (!user.Email.Equals(request.Email, StringComparison.OrdinalIgnoreCase)
            && await _userRepo.EmailExistsAsync(request.Email))
            throw new BadRequestException($"Email '{request.Email}' is already in use.");

        // Check for duplicate username (except for this user)
        if (!user.Username.Equals(request.Username, StringComparison.OrdinalIgnoreCase)
            && await _userRepo.UsernameExistsAsync(request.Username))
            throw new BadRequestException($"Username '{request.Username}' is already in use.");

        if (request.RoleId.HasValue)
        {
            var roleExists = await _roleRepo.GetEntityWithSpec(new RoleByIdSpec(request.RoleId.Value));
            if (roleExists is null)
                throw new BadRequestException($"Role ID '{request.RoleId}' does not exist.");
        }

        var previousEmail = user.Email;

        user.Username = request.Username;
        user.Email = request.Email;
        if (request.RoleId.HasValue && request.RoleId.Value != user.RoleId)
            user.Role = null; // Prevent the detached, previously loaded Role navigation from overriding the new foreign key.

        user.RoleId = request.RoleId ?? user.RoleId;  // null → keep the old role
        user.IsActive = request.IsActive;
        user.UpdatedAt = DateTime.UtcNow;

        _userRepo.Update(user);
        await _userRepo.SaveChangesAsync();

        foreach (var email in new[] { previousEmail, user.Email }.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            await _permissionCache.RemoveAsync(email);
        }

        return MapToResponse(user);
    }

    // ── DELETE ───────────────────────────────────────────────────────────────

    public async Task DeleteUserAsync(Guid id)
    {
        var user = await _userRepo.GetEntityWithSpec(new UserByIdSpec(id))
            ?? throw new NotFoundException($"User not found with ID: {id}");

        _userRepo.Delete(user);
        await _userRepo.SaveChangesAsync();
        await _permissionCache.RemoveAsync(user.Email);
    }

    // ── RESET PASSWORD ───────────────────────────────────────────────────────

    public async Task ResetPasswordAsync(Guid id, ResetPasswordRequest request)
    {
        var user = await _userRepo.GetEntityWithSpec(new UserByIdSpec(id))
            ?? throw new NotFoundException($"User not found with ID: {id}");

        user.PasswordHash = BC.HashPassword(request.NewPassword);
        user.UpdatedAt = DateTime.UtcNow;

        _userRepo.Update(user);
        await _userRepo.SaveChangesAsync();
    }

    // ── MAP TO RESPONSE ──────────────────────────────────────────────────────

    private static UserResponse MapToResponse(AppUser user) => new()
    {
        Id = user.Id,
        Username = user.Username,
        Email = user.Email,
        IsActive = user.IsActive,
        CreatedAt = user.CreatedAt,
        UpdatedAt = user.UpdatedAt,
        Role = user.Role is null ? null : new UserResponse.RoleDto
        {
            Id = user.Role.Id,
            Name = user.Role.Name,
        },
    };
}

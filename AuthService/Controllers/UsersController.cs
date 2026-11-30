using AuthService.Models.Request;
using AuthService.Models.Response;
using AuthService.Services.Interface;
using CommonService.Annotations;
using CommonService.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.Controllers;

[ApiController]
[Route("api/v1/users")]
[Authorize(Roles = "ADMIN")]
public class UsersController : ControllerBase
{
    private readonly IUserService _userService;

    public UsersController(IUserService userService)
    {
        _userService = userService;
    }

    // GET /api/v1/users?searchTerm=john&isActive=true&roleId=...&pageNumber=1&pageSize=10
    [HttpGet]
    [ApiMessage("Users retrieved successfully.")]
    public async Task<ActionResult<ResultPaginationDto<UserResponse>>> GetAll(
        [FromQuery] UserFilterRequest filter)
    {
        var result = await _userService.GetAllUsersAsync(filter);
        return Ok(result);
    }

    // GET /api/v1/users/{id}
    [HttpGet("{id:guid}")]
    [ApiMessage("User details retrieved successfully.")]
    public async Task<ActionResult<UserResponse>> GetById(Guid id)
    {
        var user = await _userService.GetUserByIdAsync(id);
        return Ok(user);
    }

    // POST /api/v1/users
    [HttpPost]
    [ApiMessage("User created successfully.")]
    public async Task<ActionResult<UserResponse>> Create([FromBody] CreateUserRequest request)
    {
        var user = await _userService.CreateUserAsync(request);
        return StatusCode(201, user);
    }

    // PUT /api/v1/users/{id}
    [HttpPut("{id:guid}")]
    [ApiMessage("User updated successfully.")]
    public async Task<ActionResult<UserResponse>> Update(Guid id, [FromBody] UpdateUserRequest request)
    {
        var user = await _userService.UpdateUserAsync(id, request);
        return Ok(user);
    }

    // DELETE /api/v1/users/{id}
    [HttpDelete("{id:guid}")]
    [ApiMessage("User deleted successfully.")]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _userService.DeleteUserAsync(id);
        return Ok(null);
    }

    // PATCH /api/v1/users/{id}/reset-password
    [HttpPatch("{id:guid}/reset-password")]
    [ApiMessage("Password reset successfully.")]
    public async Task<IActionResult> ResetPassword(Guid id, [FromBody] ResetPasswordRequest request)
    {
        await _userService.ResetPasswordAsync(id, request);
        return Ok(null);
    }
}

using CommonService.Annotations;
using CommonService.Common;
using CustomerService.Models.Request;
using CustomerService.Models.Response;
using CustomerService.Services.Interface;
using CustomerService.Utils.Enum;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using CommonService.Filters;

namespace CustomerService.Controllers;

[ApiController]
[Route("api/v1/customers")]
public class CustomersController : ControllerBase
{
    private readonly ICustomerService _customerService;

    public CustomersController(ICustomerService customerService)
    {
        _customerService = customerService;
    }

    // GET: /api/customers?searchTerm=Nguyen&status=0&pageNumber=1&pageSize=10
    [HttpGet]
    [RequiresPermission("GET", "/api/v1/customers")]
    [ApiMessage("Customers retrieved successfully.")]
    public async Task<ActionResult<ResultPaginationDto<CustomerResponse>>> GetAllCustomers(
        [FromQuery] CustomerFilterRequest filter)
    {
        var result = await _customerService.GetPagedCustomersAsync(filter);
        return Ok(result);
    }

    // GET: /api/customers/{id}
    [HttpGet("{id}")]
    [RequiresPermission("GET", "/api/v1/customers/{id}")]
    [ApiMessage("Customer retrieved successfully.")]
    public async Task<ActionResult<CustomerResponse>> GetCustomerById(Guid id)
    {
        var customer = await _customerService.GetCustomerByIdAsync(id);
        return Ok(customer);
    }

    // POST: /api/customers
    [HttpPost]
    [RequiresPermission("POST", "/api/v1/customers")]
    [ApiMessage("Customer created successfully.")]
    public async Task<ActionResult<CustomerResponse>> CreateCustomer(
        [FromBody] CreateCustomerRequest request)
    {
        var customer = await _customerService.CreateCustomerAsync(request);
        return StatusCode(201, customer);
    }

    // GET: authenticated customer's own profile
    [Authorize]
    [HttpGet("{id}/profile")]
    [ApiMessage("Profile retrieved successfully.")]
    public async Task<ActionResult<CustomerResponse>> GetOwnProfile(Guid id)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (!Guid.TryParse(userId, out var authenticatedUserId) ||
            authenticatedUserId != id)
        {
            return Forbid();
        }

        var customer = await _customerService.GetCustomerByIdAsync(id);
        return Ok(customer);
    }
    // PUT: /api/customers/{id}
    [Authorize]
    [HttpPut("{id}/profile")]
    [ApiMessage("Profile information updated successfully.")]
    public async Task<ActionResult<CustomerResponse>> UpdateOwnProfile(
        Guid id, [FromBody] UpdateCustomerRequest request)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (!Guid.TryParse(userId, out var authenticatedUserId) ||
            authenticatedUserId != id)
        {
            return Forbid();
        }

        var customer = await _customerService.UpdateCustomerAsync(id, request);
        return Ok(customer);
    }

    // Admin-only customer update
    [HttpPut("{id}")]
    [RequiresPermission("PUT", "/api/v1/customers/{id}")]
    [ApiMessage("Customer information updated successfully.")]
    public async Task<ActionResult<CustomerResponse>> UpdateCustomer(
        Guid id, [FromBody] UpdateCustomerRequest request)
    {
        var customer = await _customerService.UpdateCustomerAsync(id, request);
        return Ok(customer);
    }

    // DELETE: /api/customers/{id}  (Soft delete)
    [HttpDelete("{id}")]
    [RequiresPermission("DELETE", "/api/v1/customers/{id}")]
    [ApiMessage("Customer deleted successfully.")]
    public async Task<IActionResult> DeleteCustomer(Guid id)
    {
        await _customerService.DeleteCustomerAsync(id);
        return Ok(null);
    }

    // PATCH: /api/customers/{id}/status
    [HttpPatch("{id}/status")]
    [RequiresPermission("PATCH", "/api/v1/customers/{id}/status")]
    [ApiMessage("Customer status updated successfully.")]
    public async Task<IActionResult> ToggleBlockCustomer(
        Guid id, [FromBody] CustomerStatus newStatus)
    {
        await _customerService.ToggleBlockCustomerAsync(id, newStatus);
        return Ok(null);
    }
}

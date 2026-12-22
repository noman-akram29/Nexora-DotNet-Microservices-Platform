using CommonService.Annotations;
using CommonService.Common;
using Microsoft.AspNetCore.Mvc;
using OrderService.Models.Request;
using OrderService.Models.Response;
using OrderService.Services.Interfaces;
using OrderService.Utils.Enums;

using System.Security.Claims;
using CommonService.Filters;

namespace OrderService.Controllers;

[ApiController]
[Route("api/v1/orders")]
public class OrdersController : ControllerBase
{
    private readonly IOrderService _orderService;

    public OrdersController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    // GET: /api/orders?pageNumber=1&pageSize=10&status=Processing&searchTerm=Nguyen
    [HttpGet]
    [RequiresPermission("GET", "/api/v1/orders")]
    [ApiMessage("Orders retrieved successfully.")]
    public async Task<ActionResult<ResultPaginationDto<OrderResponse>>> GetAllOrders([FromQuery] OrderFilterRequest filter)
    {
        var isAdmin = User.IsInRole("ADMIN");
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!isAdmin && !Guid.TryParse(userId, out _)) return Unauthorized();
        Guid? customerId = isAdmin ? null : Guid.Parse(userId!);
        var result = await _orderService.GetPagedOrdersAsync(filter, customerId);
        return Ok(result);
    }

    [HttpGet("{id}")]
    [RequiresPermission("GET", "/api/v1/orders/{id}")]
    [ApiMessage("Order retrieved successfully.")]
    public async Task<ActionResult<OrderResponse>> GetOrderById(Guid id)
    {
        var isAdmin = User.IsInRole("ADMIN");
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!isAdmin && !Guid.TryParse(userId, out _)) return Unauthorized();
        Guid? customerId = isAdmin ? null : Guid.Parse(userId!);
        var order = await _orderService.GetOrderByIdAsync(id, customerId);
        return Ok(order);
    }
    // POST: /api/orders
    [HttpPost]
    [RequiresPermission("POST", "/api/v1/orders")]
    [ApiMessage("Order created successfully.")]
    public async Task<ActionResult<OrderResponse>> CreateOrder([FromBody] CreateOrderRequest request)
    {
        // Directly read from JWT Claims decoded automatically by Middleware
        Guid? customerId = null;
        var userIdString = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        
        if (Guid.TryParse(userIdString, out var parsedId))
            customerId = parsedId;

        var newOrder = await _orderService.CreateOrderAsync(request, customerId);
        return StatusCode(201, newOrder);
    }

    // PUT: /api/orders/{id}/status
    [HttpPut("{id}/status")]
    [RequiresPermission("PUT", "/api/v1/orders/{id}/status")]
    [ApiMessage("Order status updated successfully.")]
    public async Task<IActionResult> UpdateOrderStatus(Guid id, [FromBody] OrderStatus newStatus)
    {
        var result = await _orderService.UpdateOrderStatusAsync(id, newStatus);
        return Ok(result);
    }
}

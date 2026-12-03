using CommonService.Common;
using CommonService.Events;
using MassTransit;
using OrderService.Models;
using OrderService.Models.Request;
using OrderService.Models.Response;
using OrderService.Repository.Interface;
using OrderService.Services.Interface;
using OrderService.Specifications;
using OrderService.Utils.Enum;
using OrderService.Data;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace OrderService.Services;

public class OrderServiceImpl : IOrderService
{
    private readonly IOrderRepository _orderRepo;
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly OrderDbContext _dbContext;
    private readonly IHttpClientFactory _httpClientFactory;

    public OrderServiceImpl(IOrderRepository orderRepo, IPublishEndpoint publishEndpoint, OrderDbContext dbContext, IHttpClientFactory httpClientFactory)
    {
        _orderRepo = orderRepo;
        _publishEndpoint = publishEndpoint;
        _dbContext = dbContext;
        _httpClientFactory = httpClientFactory;
    }

    public async Task<ResultPaginationDto<OrderResponse>> GetPagedOrdersAsync(OrderFilterRequest filter, Guid? customerId)
    {
        var fromDate = filter.FromDate.HasValue ? DateTime.SpecifyKind(filter.FromDate.Value, DateTimeKind.Utc) : (DateTime?)null;
        var toDate = filter.ToDate.HasValue ? DateTime.SpecifyKind(filter.ToDate.Value, DateTimeKind.Utc) : (DateTime?)null;
        var effectiveCustomerId = customerId ?? filter.CustomerId;
        var spec = new OrderFilterSpec(effectiveCustomerId, filter.Status, fromDate, toDate, filter.SearchTerm, filter.SortBy, filter.IsDescending, filter.PageNumber, filter.PageSize);
        var countSpec = new OrderFilterCountSpec(effectiveCustomerId, filter.Status, fromDate, toDate, filter.SearchTerm);
        var orders = await _orderRepo.ListAsync(spec);
        var totalCount = await _orderRepo.CountAsync(countSpec);
        return new ResultPaginationDto<OrderResponse>(orders.Select(MapToResponse).ToList(), filter.PageNumber, filter.PageSize, totalCount);
    }

    public async Task<OrderResponse> GetOrderByIdAsync(Guid id, Guid? customerId)
    {
        var spec = new OrderWithItemsSpec(id);
        var order = await _orderRepo.GetEntityWithSpec(spec);
        if (order == null) throw new CommonService.Exceptions.NotFoundException($"Order not found with ID: {id}");
        if (customerId.HasValue && order.CustomerId != customerId.Value) throw new CommonService.Exceptions.NotFoundException("Order not found.");
        return MapToResponse(order);
    }

    public async Task<OrderResponse> CreateOrderAsync(CreateOrderRequest request, Guid? customerId)
{
if (request == null)
throw new CommonService.Exceptions.BadRequestException("Order request is required.");

if (request.Items == null || request.Items.Count == 0)
throw new CommonService.Exceptions.BadRequestException("An order must contain at least one product.");

if (request.ShippingFee < 0)
throw new CommonService.Exceptions.BadRequestException("Shipping fee cannot be negative.");

if (!System.Enum.IsDefined(typeof(PaymentMethod), request.PaymentMethod))
throw new CommonService.Exceptions.BadRequestException("Invalid payment method.");

if (customerId == Guid.Empty)
throw new CommonService.Exceptions.BadRequestException("Invalid customer identity.");

if (request.Items.Any(i => i.ProductId == Guid.Empty || i.Quantity <= 0))
throw new CommonService.Exceptions.BadRequestException("Every order item requires a valid product and positive quantity.");

if (request.Items.GroupBy(i => i.ProductId).Any(g => g.Count() > 1))
throw new CommonService.Exceptions.BadRequestException("Duplicate product lines are not allowed.");

string finalCustomerName = request.CustomerName;

if (customerId.HasValue)
{
var profile = await _dbContext.Set<CustomerProfile>().FindAsync(customerId.Value);

if (profile == null)
throw new CommonService.Exceptions.BadRequestException("Customer profile is not available.");

finalCustomerName = profile.FullName;
}

var client = _httpClientFactory.CreateClient("ProductService");
var orderItems = new List<OrderItem>();

foreach (var requestedItem in request.Items)
{
using var response = await client.GetAsync(
$"api/v1/products/{requestedItem.ProductId}");

if (!response.IsSuccessStatusCode)
throw new CommonService.Exceptions.BadRequestException(
$"Product {requestedItem.ProductId} could not be validated by ProductService.");

using var document = await JsonDocument.ParseAsync(
await response.Content.ReadAsStreamAsync());

var root = document.RootElement;
var data = TryGetProperty(root, "Data");

if (data.ValueKind != JsonValueKind.Object)
throw new CommonService.Exceptions.BadRequestException("ProductService returned an invalid response.");

var returnedId = TryGetProperty(data, "Id").GetGuid();
var name = TryGetProperty(data, "Name").GetString() ?? string.Empty;
var status = TryGetProperty(data, "Status").GetString() ?? string.Empty;
var isDeleted = TryGetProperty(data, "IsDeleted").GetBoolean();
var stock = TryGetProperty(data, "StockQuantity").GetInt32();
var price = TryGetProperty(data, "Price").GetDecimal();
var cost = TryGetProperty(data, "CostPrice").GetDecimal();

if (returnedId != requestedItem.ProductId)
throw new CommonService.Exceptions.BadRequestException("ProductService returned a mismatched product.");

if (isDeleted || !string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase))
throw new CommonService.Exceptions.BadRequestException($"Product '{name}' is not available for ordering.");

if (stock < requestedItem.Quantity)
throw new CommonService.Exceptions.BadRequestException($"Insufficient stock for product '{name}'.");

if (price < 0 || cost < 0)
throw new CommonService.Exceptions.BadRequestException($"Product '{name}' has invalid pricing.");

orderItems.Add(new OrderItem
{
Id = Guid.NewGuid(),
ProductId = returnedId,
ProductName = name,
Quantity = requestedItem.Quantity,
UnitPrice = price,
UnitCost = cost
});
}

var newOrder = new Order
{
Id = Guid.NewGuid(),
CustomerId = customerId,
CustomerName = finalCustomerName,
CustomerPhone = request.CustomerPhone,
ShippingAddress = request.ShippingAddress,
PaymentMethod = request.PaymentMethod,
ShippingFee = request.ShippingFee,
Note = request.Note,
Status = OrderStatus.New,
CreatedAt = DateTime.UtcNow,
Items = orderItems
};

await _orderRepo.AddAsync(newOrder);

await _publishEndpoint.Publish(new OrderCreatedEvent
{
OrderId = newOrder.Id,
CustomerId = newOrder.CustomerId,
CustomerName = newOrder.CustomerName,
CustomerPhone = newOrder.CustomerPhone,
SubTotal = newOrder.SubTotal,
ShippingFee = newOrder.ShippingFee,
TotalAmount = newOrder.TotalAmount,
PaymentMethod = newOrder.PaymentMethod.ToString(),
ProcessedAt = newOrder.CreatedAt,
Items = newOrder.Items.Select(i => new OrderItemInfo
{
ProductId = i.ProductId,
ProductName = i.ProductName,
Quantity = i.Quantity,
UnitPrice = i.UnitPrice,
UnitCost = i.UnitCost
}).ToList()
});

await _orderRepo.SaveChangesAsync();
return MapToResponse(newOrder);
}

private static JsonElement TryGetProperty(JsonElement element, string propertyName)
{
foreach (var property in element.EnumerateObject())
{
if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
return property.Value;
}

throw new CommonService.Exceptions.BadRequestException(
$"ProductService response is missing required field '{propertyName}'.");
}
    public async Task<OrderResponse> UpdateOrderStatusAsync(Guid orderId, OrderStatus newStatus)
    {
        if (!System.Enum.IsDefined(typeof(OrderStatus), newStatus))
            throw new CommonService.Exceptions.BadRequestException("Invalid order status.");

        await using var transaction = await _dbContext.Database.BeginTransactionAsync();

        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({orderId.ToString()}, 0))");

        var spec = new OrderWithItemsSpec(orderId);
        var order = await _orderRepo.GetEntityWithSpec(spec);

        if (order == null)
            throw new CommonService.Exceptions.NotFoundException(
                $"Cannot update order: order with ID {orderId} was not found.");

        var oldStatus = order.Status;

        var validTransition = oldStatus switch
        {
            OrderStatus.New =>
                newStatus is OrderStatus.Processing or OrderStatus.Cancelled,

            OrderStatus.Processing =>
                newStatus is OrderStatus.Shipping or OrderStatus.Completed or OrderStatus.Cancelled,

            OrderStatus.Shipping =>
                newStatus is OrderStatus.Completed or OrderStatus.Cancelled,

            _ => false
        };

        if (!validTransition)
            throw new CommonService.Exceptions.BadRequestException(
                $"Order status transition from '{oldStatus}' to '{newStatus}' is not allowed.");

        var processedAt = DateTime.UtcNow;

        var items = order.Items.Select(i => new OrderItemInfo
        {
            ProductId = i.ProductId,
            ProductName = i.ProductName,
            Quantity = i.Quantity,
            UnitPrice = i.UnitPrice,
            UnitCost = i.UnitCost
        }).ToList();

        order.Status = newStatus;
        _orderRepo.Update(order);

        await _publishEndpoint.Publish(new OrderStatusChangedEvent
        {
            OrderId = order.Id,
            CustomerId = order.CustomerId,
            OldStatus = oldStatus.ToString(),
            NewStatus = newStatus.ToString(),
            TotalAmount = order.TotalAmount,
            PaymentMethod = order.PaymentMethod.ToString(),
            ProcessedAt = processedAt,
            Items = items
        });

        if (newStatus == OrderStatus.Completed)
        {
            await _publishEndpoint.Publish(new OrderCompletedEvent
            {
                OrderId = order.Id,
                CustomerId = order.CustomerId,
                CompletedAt = processedAt,
                ProcessedAt = processedAt,
                Items = items
            });
        }

        await _dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        return MapToResponse(order);
    }

    public async Task UpdateOrderStatusIfNewAsync(Guid orderId, OrderStatus newStatus)
    {
        if (newStatus != OrderStatus.Processing)
            throw new CommonService.Exceptions.BadRequestException(
                "Payment confirmation can only move an order to Processing.");

        await using var transaction = await _dbContext.Database.BeginTransactionAsync();

        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({orderId.ToString()}, 0))");

        var spec = new OrderWithItemsSpec(orderId);
        var order = await _orderRepo.GetEntityWithSpec(spec);

        if (order == null || order.Status != OrderStatus.New)
        {
            await transaction.CommitAsync();
            return;
        }

        var oldStatus = order.Status;
        order.Status = OrderStatus.Processing;
        _orderRepo.Update(order);

        await _publishEndpoint.Publish(new OrderStatusChangedEvent
        {
            OrderId = order.Id,
            CustomerId = order.CustomerId,
            OldStatus = oldStatus.ToString(),
            NewStatus = OrderStatus.Processing.ToString(),
            TotalAmount = order.TotalAmount,
            PaymentMethod = order.PaymentMethod.ToString(),
            ProcessedAt = DateTime.UtcNow,
            Items = order.Items.Select(i => new OrderItemInfo
            {
                ProductId = i.ProductId,
                ProductName = i.ProductName,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice,
                UnitCost = i.UnitCost
            }).ToList()
        });

        await _dbContext.SaveChangesAsync();
        await transaction.CommitAsync();
    }
    private OrderResponse MapToResponse(Order order)
    {
        return new OrderResponse
        {
            Id = order.Id,
            CustomerName = order.CustomerName,
            CustomerPhone = order.CustomerPhone,
            ShippingAddress = order.ShippingAddress,
            TotalAmount = order.TotalAmount,
            CreatedAt = order.CreatedAt,
            Status = order.Status.ToString(),
            PaymentMethod = order.PaymentMethod.ToString(),

            Items = order.Items.Select(i => new OrderItemResponse
            {
                ProductId = i.ProductId,
                ProductName = i.ProductName,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice,
                TotalPrice = i.TotalPrice
            }).ToList()
        };
    }
}

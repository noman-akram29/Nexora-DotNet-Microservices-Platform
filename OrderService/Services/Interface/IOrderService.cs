using CommonService.Common;
using OrderService.Models.Request;
using OrderService.Models.Response;
using OrderService.Utils.Enum;

namespace OrderService.Services.Interface;

public interface IOrderService
{
    Task<ResultPaginationDto<OrderResponse>> GetPagedOrdersAsync(OrderFilterRequest filter, Guid? customerId);
    Task<OrderResponse> GetOrderByIdAsync(Guid id, Guid? customerId);
    Task<OrderResponse> CreateOrderAsync(CreateOrderRequest request, Guid? customerId);
    Task<OrderResponse> UpdateOrderStatusAsync(Guid orderId, OrderStatus newStatus);

    /// <summary>
    /// Only update the status if the order is in New status.
    /// Used by PaymentSucceededConsumer: BankTransfer/Momo confirms payment first â†’ start processing
    /// </summary>
    Task UpdateOrderStatusIfNewAsync(Guid orderId, OrderStatus newStatus);
}
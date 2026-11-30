using CommonService.Events;
using MassTransit;
using OrderService.Services.Interface;
using OrderService.Utils.Enum;

namespace OrderService.Consumers;

/// <summary>
/// Listen to PaymentSucceededEvent from PaymentService.
///
/// BankTransfer / Momo flow:
///   Customer transfers money → Admin confirms → PaymentSucceededEvent
///   → Order is in "New" → change to "Processing" (start packing/shipping)
///
/// COD flow:
///   Admin delivers + collects cash → Admin confirms → PaymentSucceededEvent
///   → Order is "Completed" → no need to change status, only CustomerService needs to clear debt
/// </summary>
public class OrderPaymentSucceededConsumer : IConsumer<PaymentSucceededEvent>
{
    private readonly IOrderService _orderService;
    private readonly ILogger<OrderPaymentSucceededConsumer> _logger;

    public OrderPaymentSucceededConsumer(IOrderService orderService, ILogger<OrderPaymentSucceededConsumer> logger)
    {
        _orderService = orderService;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<PaymentSucceededEvent> context)
    {
        var ev = context.Message;

        _logger.LogInformation(
            "[OrderService] Receive PaymentSucceededEvent — OrderId: {OrderId}, Amount: {Amount}",
            ev.OrderId, ev.Amount);

        try
        {
            // Only switch to Processing if currently New
            // (i.e., payment before delivery — BankTransfer/Momo)
            // COD: orders already Completed before → no-op here
            await _orderService.UpdateOrderStatusIfNewAsync(ev.OrderId, OrderStatus.Processing);
        }
        catch (Exception ex)
        {
            // Log and do not throw → avoid infinite requeue
            _logger.LogWarning(
                "[OrderService] PaymentSucceededConsumer skips OrderId={OrderId}: {Message}",
                ev.OrderId, ex.Message);
        }
    }
}

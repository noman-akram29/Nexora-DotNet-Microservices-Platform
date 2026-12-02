using CommonService.Events;
using MassTransit;
using OrderService.Services.Interface;
using OrderService.Utils.Enum;

namespace OrderService.Consumers;

public class OrderPaymentSucceededConsumer : IConsumer<PaymentSucceededEvent>
{
    private readonly IOrderService _orderService;
    private readonly ILogger<OrderPaymentSucceededConsumer> _logger;

    public OrderPaymentSucceededConsumer(
        IOrderService orderService,
        ILogger<OrderPaymentSucceededConsumer> logger)
    {
        _orderService = orderService;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<PaymentSucceededEvent> context)
    {
        var ev = context.Message;

        _logger.LogInformation(
            "[OrderService] Received PaymentSucceededEvent. OrderId: {OrderId}, Amount: {Amount}",
            ev.OrderId, ev.Amount);

        // Exceptions intentionally propagate so MassTransit can retry/fault the message.
        await _orderService.UpdateOrderStatusIfNewAsync(
            ev.OrderId, OrderStatus.Processing);
    }
}

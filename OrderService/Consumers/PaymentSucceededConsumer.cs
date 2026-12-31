using CommonService.Events;
using MassTransit;
using OrderService.Services.Interfaces;
using OrderService.Utils.Enums;

namespace OrderService.Consumers;

public class OrderPaymentSucceededConsumer : IConsumer<PaymentSucceededEvent>
{
    private static readonly Action<ILogger, Guid, decimal, Exception?> PaymentSucceeded =
        LoggerMessage.Define<Guid, decimal>(
            LogLevel.Information,
            new EventId(1, nameof(PaymentSucceeded)),
            "[OrderService] Received PaymentSucceededEvent. OrderId: {OrderId}, Amount: {Amount}");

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

        PaymentSucceeded(_logger, ev.OrderId, ev.Amount, null);

        // Exceptions intentionally propagate so MassTransit can retry/fault the message.
        await _orderService.UpdateOrderStatusIfNewAsync(
            ev.OrderId, OrderStatus.Processing);
    }
}

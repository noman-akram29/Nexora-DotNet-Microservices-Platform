
using CommonService.Events;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using OrderService.Consumers;
using OrderService.Services.Interfaces;
using OrderService.Utils.Enums;
using Xunit;

namespace Nexora.UnitTests;

public sealed class PaymentSucceededConsumerRegressionTests
{
    private readonly Mock<IOrderService> _orderService = new();

    private OrderPaymentSucceededConsumer CreateConsumer() =>
        new(
            _orderService.Object,
            NullLogger<OrderPaymentSucceededConsumer>.Instance);

    [Fact]
    public async Task Consume_ValidPaymentEvent_RequestsProcessingForCorrectOrder()
    {
        var orderId = Guid.NewGuid();

        var context = Mock.Of<MassTransit.ConsumeContext<PaymentSucceededEvent>>(
            x => x.Message == new PaymentSucceededEvent
            {
                OrderId = orderId,
                Amount = 125m
            });

        await CreateConsumer().Consume(context);

        _orderService.Verify(
            x => x.UpdateOrderStatusIfNewAsync(
                orderId,
                OrderStatus.Processing),
            Times.Once);
    }

    [Fact]
    public async Task Consume_OrderServiceFails_PropagatesExceptionForRetry()
    {
        var orderId = Guid.NewGuid();

        var expected = new InvalidOperationException("Order database unavailable");

        _orderService
            .Setup(x => x.UpdateOrderStatusIfNewAsync(
                orderId,
                OrderStatus.Processing))
            .ThrowsAsync(expected);

        var context = Mock.Of<MassTransit.ConsumeContext<PaymentSucceededEvent>>(
            x => x.Message == new PaymentSucceededEvent
            {
                OrderId = orderId,
                Amount = 125m
            });

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateConsumer().Consume(context));

        Assert.Same(expected, actual);
    }
}

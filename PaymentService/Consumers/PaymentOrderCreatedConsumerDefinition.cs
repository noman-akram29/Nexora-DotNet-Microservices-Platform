using MassTransit;

namespace PaymentService.Consumers;

public sealed class PaymentOrderCreatedConsumerDefinition
    : ConsumerDefinition<OrderCreatedConsumer>
{
    public PaymentOrderCreatedConsumerDefinition()
    {
        EndpointName = "payment-order-created";
    }
}
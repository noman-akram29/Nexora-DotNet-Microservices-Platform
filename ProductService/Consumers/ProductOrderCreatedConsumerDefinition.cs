using MassTransit;

namespace ProductService.Consumers;

public sealed class ProductOrderCreatedConsumerDefinition
    : ConsumerDefinition<OrderCreatedConsumer>
{
    public ProductOrderCreatedConsumerDefinition()
    {
        EndpointName = "product-order-created";
    }
}
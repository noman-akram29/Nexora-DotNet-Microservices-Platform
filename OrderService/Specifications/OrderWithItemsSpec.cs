using CommonService.Specifications;
using OrderService.Models;

namespace OrderService.Specifications;

/// <summary>
/// Specification to get the details of an order by ID (including Items)
/// </summary>
public class OrderWithItemsSpec : BaseSpecification<Order>
{
    public OrderWithItemsSpec(Guid orderId) : base(o => o.Id == orderId)
    {
        AddInclude(o => o.Items);
    }
}

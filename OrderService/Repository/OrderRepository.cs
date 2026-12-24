using CommonService.Repository;
using OrderService.Data;
using OrderService.Models;
using OrderService.Repository.Interfaces;

namespace OrderService.Repository;

/// <summary>
/// Inherit from GenericRepository to have CRUD + Specification for free.
/// Just override or add methods if special logic is needed.
/// </summary>
public class OrderRepository : GenericRepository<OrderDbContext, Order>, IOrderRepository
{
    public OrderRepository(OrderDbContext context) : base(context)
    {
    }

    // If any special method is needed specifically for Order, add it here
    // For example:
    // public async Task<IEnumerable<Order>> GetOverdueOrdersAsync()
    // {
    //     return await _dbSet.Where(o => o.Status == OrderStatus.New && o.CreatedAt < DateTime.UtcNow.AddDays(-3)).ToListAsync();
    // }
}
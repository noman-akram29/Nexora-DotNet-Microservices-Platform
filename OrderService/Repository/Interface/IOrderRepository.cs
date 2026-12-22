using CommonService.Repository;
using OrderService.Models;

namespace OrderService.Repository.Interfaces;

/// <summary>
/// Inherit IGenericRepository to have CRUD + Specification available,
/// just add specific methods for Order if needed.
/// </summary>
public interface IOrderRepository : IGenericRepository<Order>
{
    // Add any specific methods for Order if needed in the future
    // For example: Task<IEnumerable<Order>> GetOverdueOrdersAsync();
}
using CommonService.Repository;
using PaymentService.Models;

namespace PaymentService.Repository.Interface;

/// <summary>
/// Inherit IGenericRepository to have CRUD + Specification.
/// Extend with additional methods specific to Payment.
/// </summary>
public interface IPaymentRepository : IGenericRepository<PaymentTransaction>
{
   /// <summary>Check if there has been a successful transaction for this OrderId (to avoid double payment)</summary>
    Task<bool> HasSuccessfulPaymentAsync(Guid orderId);

   /// <summary>Get the latest transaction of an order</summary>
    Task<PaymentTransaction?> GetLatestByOrderIdAsync(Guid orderId);
}

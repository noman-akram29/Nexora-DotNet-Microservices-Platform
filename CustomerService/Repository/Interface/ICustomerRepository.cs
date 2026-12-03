using CommonService.Repository;
using CustomerService.Models;

namespace CustomerService.Repository.Interface;

/// <summary>
/// Inherit from IGenericRepository to have CRUD + Specification.
/// Can add additional methods specific to Customer if needed.
/// </summary>
public interface ICustomerRepository : IGenericRepository<Customer>
{
    Task<IReadOnlyList<Customer>> ListAsync(
        CommonService.Specifications.ISpecification<Customer> spec,
        bool includeDeleted);

    Task<int> CountAsync(
        CommonService.Specifications.ISpecification<Customer> spec,
        bool includeDeleted);
    /// <summary>Check if the phone number already exists (to avoid duplicates)</summary>
    Task<bool> PhoneExistsAsync(string phone, Guid? excludeId = null);

    Task<bool> EmailExistsAsync(string email, Guid? excludeId = null);

    /// <summary>Get Customer information by Email</summary>
    Task<Customer?> GetByEmailAsync(string email);
}

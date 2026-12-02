using CommonService.Common;
using CustomerService.Models.Request;
using CustomerService.Models.Response;
using CustomerService.Utils.Enum;

namespace CustomerService.Services.Interface;

public interface ICustomerService
{
    /// <summary>Get the list of customers with filter + pagination</summary>
    Task<ResultPaginationDto<CustomerResponse>> GetPagedCustomersAsync(CustomerFilterRequest filter);

    /// <summary>Get details of a customer by ID</summary>
    Task<CustomerResponse> GetCustomerByIdAsync(Guid id);

    /// <summary>Create new customer</summary>
    Task<CustomerResponse> CreateCustomerAsync(CreateCustomerRequest request);

    /// <summary>Update customer information</summary>
    Task<CustomerResponse> UpdateCustomerAsync(Guid id, UpdateCustomerRequest request);

    /// <summary>Soft delete customer (according to Impl.md: do not permanently delete)</summary>
    Task DeleteCustomerAsync(Guid id);

    /// <summary>Lock / Unlock customer account</summary>
    Task ToggleBlockCustomerAsync(Guid id, CustomerStatus newStatus);
}

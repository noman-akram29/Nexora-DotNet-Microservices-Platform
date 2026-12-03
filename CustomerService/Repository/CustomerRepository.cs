using CommonService.Repository;
using CustomerService.Data;
using CustomerService.Models;
using CustomerService.Repository.Interface;
using Microsoft.EntityFrameworkCore;

namespace CustomerService.Repository;

public class CustomerRepository : GenericRepository<CustomerDbContext, Customer>, ICustomerRepository
{
    public CustomerRepository(CustomerDbContext context) : base(context)
    {
    }
    public async Task<IReadOnlyList<Customer>> ListAsync(
        CommonService.Specifications.ISpecification<Customer> spec,
        bool includeDeleted)
    {
        IQueryable<Customer> query = includeDeleted
            ? _context.Customers.IgnoreQueryFilters().AsNoTracking()
            : _context.Customers.AsNoTracking();

        return await CommonService.Specifications.SpecificationEvaluator<Customer>
            .GetQuery(query, spec)
            .ToListAsync();
    }

    public async Task<int> CountAsync(
        CommonService.Specifications.ISpecification<Customer> spec,
        bool includeDeleted)
    {
        IQueryable<Customer> query = includeDeleted
            ? _context.Customers.IgnoreQueryFilters().AsNoTracking()
            : _context.Customers.AsNoTracking();

        if (spec.Criteria != null)
            query = query.Where(spec.Criteria);

        return await query.CountAsync();
    }

    public async Task<bool> PhoneExistsAsync(string phone, Guid? excludeId = null)
    {
        // IgnoreQueryFilters() to also check records that have been soft deleted
        var query = _context.Customers.IgnoreQueryFilters()
            .Where(c => c.Phone == phone);

        if (excludeId.HasValue)
            query = query.Where(c => c.Id != excludeId.Value);

        return await query.AnyAsync();
    }

    public async Task<bool> EmailExistsAsync(string email, Guid? excludeId = null)
    {
        if (string.IsNullOrWhiteSpace(email)) return false;

        var query = _context.Customers.IgnoreQueryFilters()
            .Where(c => c.Email.ToLower() == email.ToLower());

        if (excludeId.HasValue)
            query = query.Where(c => c.Id != excludeId.Value);

        return await query.AnyAsync();
    }

    public async Task<Customer?> GetByEmailAsync(string email)
    {
        return await _context.Customers
            .FirstOrDefaultAsync(c => c.Email == email);
    }
}

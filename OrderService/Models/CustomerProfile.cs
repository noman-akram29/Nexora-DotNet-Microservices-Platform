using System;

namespace OrderService.Models;

/// <summary>
/// A materialized view copied from CustomerService to optimize queries in OrderService.
/// Thanks to this table, OrderService does not need to make HTTP calls to CustomerService when it needs to get the customer name.
/// </summary>
public class CustomerProfile
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    
   // Update when (from Event)
    public DateTime LastUpdatedAt { get; set; } = DateTime.UtcNow;
}

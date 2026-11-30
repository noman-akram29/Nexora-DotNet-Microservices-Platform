using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace OrderService.Data;

public sealed class OrderDbContextFactory
    : IDesignTimeDbContextFactory<OrderDbContext>
{
    public OrderDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__Default")
            ?? "Host=localhost;Port=5432;Database=order_db;Username=order_service;Password=design_time_only";

        var options = new DbContextOptionsBuilder<OrderDbContext>();
        options.UseNpgsql(connectionString);

        return new OrderDbContext(options.Options);
    }
}

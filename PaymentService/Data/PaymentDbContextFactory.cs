using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PaymentService.Data;

public sealed class PaymentDbContextFactory
    : IDesignTimeDbContextFactory<PaymentDbContext>
{
    public PaymentDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__Default")
            ?? "Host=localhost;Port=5432;Database=payment_db;Username=payment_service;Password=design_time_only";

        var options = new DbContextOptionsBuilder<PaymentDbContext>();
        options.UseNpgsql(connectionString);

        return new PaymentDbContext(options.Options);
    }
}

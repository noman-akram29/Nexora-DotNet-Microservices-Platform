using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AuthService.Data;

public sealed class AuthDbContextFactory
    : IDesignTimeDbContextFactory<AuthDbContext>
{
    public AuthDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__Default")
            ?? "Host=localhost;Port=5432;Database=auth_db;Username=auth_service;Password=design_time_only";

        var options = new DbContextOptionsBuilder<AuthDbContext>();
        options.UseNpgsql(connectionString);

        return new AuthDbContext(options.Options);
    }
}

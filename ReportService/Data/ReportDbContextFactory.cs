using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ReportService.Data;

public sealed class ReportDbContextFactory
    : IDesignTimeDbContextFactory<ReportDbContext>
{
    public ReportDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__Default")
            ?? "Host=localhost;Port=5432;Database=report_db;Username=report_service;Password=design_time_only";

        var options = new DbContextOptionsBuilder<ReportDbContext>();
        options.UseNpgsql(connectionString);

        return new ReportDbContext(options.Options);
    }
}

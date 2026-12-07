using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CommonService.Extensions;

/// <summary>
/// Shared health endpoints for every service.
///   /health/live  - "is the process responsive?"   Runs NO checks. Used by orchestrators to decide: restart me.
///   /health/ready - "can I serve traffic now?"     Runs checks tagged "ready". Used to decide: send me requests.
/// MassTransit registers its own message-bus check with the "ready" tag, so it is included automatically.
/// </summary>
public static class HealthExtensions
{
    public const string ReadyTag = "ready";

    public static IHealthChecksBuilder AddCommonHealthChecks(this IServiceCollection services)
        => services.AddHealthChecks();

    /// <summary>Database must be reachable, otherwise the service is NOT ready (Unhealthy -> HTTP 503).</summary>
    public static IHealthChecksBuilder AddDbReadiness<TContext>(this IHealthChecksBuilder builder)
        where TContext : DbContext
        => builder.AddCheck<DbContextHealthCheck<TContext>>(
            "postgres", failureStatus: HealthStatus.Unhealthy, tags: new[] { ReadyTag });

    /// <summary>Redis is only a cache (services fall back to the DB), so an outage means Degraded (still HTTP 200).</summary>
    public static IHealthChecksBuilder AddRedisReadiness(this IHealthChecksBuilder builder)
        => builder.AddCheck<RedisHealthCheck>(
            "redis", failureStatus: HealthStatus.Degraded, tags: new[] { ReadyTag });

    public static IEndpointRouteBuilder MapCommonHealthChecks(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = _ => false
        });

        endpoints.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(ReadyTag),

            ResponseWriter = async (context, report) =>
            {
                context.Response.ContentType = "application/json";

                await context.Response.WriteAsJsonAsync(new
                {
                    status = report.Status.ToString(),

                    entries = report.Entries.Select(entry => new
                    {
                        name = entry.Key,
                        status = entry.Value.Status.ToString(),
                        description = entry.Value.Description,
                        tags = entry.Value.Tags,
                        data = entry.Value.Data
                    })
                });
            }
        });

        return endpoints;
    }
}

internal sealed class DbContextHealthCheck<TContext> : IHealthCheck where TContext : DbContext
{
    private readonly TContext _db;

    public DbContextHealthCheck(TContext db) => _db = db;

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(2));

            return await _db.Database.CanConnectAsync(cts.Token)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Database is unreachable.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Database check failed.", ex);
        }
    }
}

internal sealed class RedisHealthCheck : IHealthCheck
{
    private readonly IDistributedCache _cache;

    public RedisHealthCheck(IDistributedCache cache) => _cache = cache;

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(2));

            await _cache.GetAsync("health:probe", cts.Token);
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Degraded("Redis unreachable; running without cache.", ex);
        }
    }
}
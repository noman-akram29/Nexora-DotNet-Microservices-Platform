# Fallback Error Handling Guide: Calling the Database Directly When Redis Is Down

This approach (Fallback to Database) ensures the system remains operational (resilient) even if Redis experiences a connection failure or outage. When Redis does not respond, the system opens a direct connection to the Database to query the user's permissions.

> **⚠️ NOTE ABOUT THE NEW ARCHITECTURE (Anti-pattern in Microservices)**
>
> This approach has a critical drawback: It forces other services (such as `AggregatorService` and `CustomerService`) to **know about the AuthService Database**. This violates the principle "Each Microservice has its own DB and must not access another service's DB".
> However, if you use one shared Database (Monolithic DB) for the entire system, this approach is completely feasible and highly efficient.

Below is a detailed 2-step guide for implementation.

---

## Step 1: Create the Fallback Interface in CommonService

Instead of requiring `CommonService` to install EntityFramework and directly reference `AuthDbContext` (which would create an undesirable circular dependency), we use the **Dependency Inversion (DI)** principle.
`CommonService` will define an interface named `IFallbackPermissionProvider`, and any services that use the Filter will implement this interface themselves.

Create file `CommonService/Interface/IFallbackPermissionProvider.cs`:

```csharp
using CommonService.Models;

namespace CommonService.Interface;

/// <summary>
/// Interface that provides fallback data when Redis is down.
/// Microservices (such as AuthService and AggregatorService) implement this interface
/// in their own way (query the DB or call an HTTP API as appropriate).
/// </summary>
public interface IFallbackPermissionProvider
{
    Task<List<PermissionCacheDto>?> GetPermissionsFallbackAsync(string email);
}
```

---

## Step 2: Wrap `try-catch` in `RequiresPermissionFilter`

Update `RequiresPermissionFilter.cs` in `CommonService` to catch Redis errors and call the Fallback Interface above.

```csharp
using StackExchange.Redis; // Add the library for catching Redis errors
using Microsoft.Extensions.Logging;
using CommonService.Interface;

public class RequiresPermissionFilter : IAsyncAuthorizationFilter
{
    // ... existing code ...

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        // 1-3. Existing code checks the attribute, authentication, and extracts email...
        string email = "..."; 
        
        List<PermissionCacheDto>? permissions = null;
        var cache = context.HttpContext.RequestServices.GetRequiredService<ICacheService>();
        var logger = context.HttpContext.RequestServices.GetRequiredService<ILogger<RequiresPermissionFilter>>();

        // 4. TRY READING FROM REDIS WITH TRY-CATCH
        try
        {
            permissions = await cache.GetAsync<List<PermissionCacheDto>>($"perm:{email}");
        }
        catch (RedisConnectionException ex) // Catch the error when Redis is down
        {
            logger.LogWarning(ex, "⚠️ Redis is down! Activating Database fallback mode for user: {Email}", email);
            
            // HANDLE THE FALLBACK HERE
            // Get the IFallbackPermissionProvider service from the DI Container
            var fallbackProvider = context.HttpContext.RequestServices.GetService<IFallbackPermissionProvider>();
            
            if (fallbackProvider != null)
            {
                permissions = await fallbackProvider.GetPermissionsFallbackAsync(email);
            }
            else
            {
                logger.LogError("IFallbackPermissionProvider was not found to handle the fallback when Redis is down!");
            }
        }

        // 5. Perform the final permission check (whether retrieved from Redis or DB, this part is identical)
        if (permissions == null || permissions.Count == 0)
        {
            SetResponse(context, 403, "Forbidden", "The login session has expired, or Redis is down and the DB is empty.");
            return;
        }

        // 6. Loop through the list and check MatchPath...
    }
}
```

---

## Step 3: Implement the Fallback Directly into the Database in AuthService

Now for the individual microservices (for example, `AuthService`, because it contains `AuthDbContext`).

Create class `DatabaseFallbackProvider` in `AuthService/Services`:

```csharp
using CommonService.Interface;
using CommonService.Models;
using AuthService.Data;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Services;

public class DatabaseFallbackProvider : IFallbackPermissionProvider
{
    private readonly AuthDbContext _dbContext;

    public DatabaseFallbackProvider(AuthDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<PermissionCacheDto>?> GetPermissionsFallbackAsync(string email)
    {
        // Use ef-core to query directly from the DB (This is the same approach used by PermissionInterceptor!)
        var user = await _dbContext.Users
            .Include(u => u.Role)
                .ThenInclude(r => r.Permissions)
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email == email);

        if (user?.Role?.Permissions == null) return null;

        return user.Role.Permissions.Select(p => new PermissionCacheDto
        {
            ApiPath = p.ApiPath,
            Method = p.Method,
            Module = p.Module
        }).ToList();
    }
}
```

In **AuthService**'s `Program.cs`, simply inject it:

```csharp
// Inject into DI so RequiresPermissionFilter can recognize it
builder.Services.AddScoped<IFallbackPermissionProvider, DatabaseFallbackProvider>();
```

---

## Step 4: How to Handle AggregatorService? (Important)

`AggregatorService` does not have `AuthDbContext` at all. If `RequiresPermissionFilter` is run in `AggregatorService` and Redis goes down, what should it do?

You have 2 options:

**Option A: Make an exception and allow a direct connection to the Auth DB**
Copy the `ConnectionString` to `AggregatorService`, install the EntityFramework package, copy `AuthDbContext` over, and declare it exactly as in step 3. => **Very dirty code because 2 services access 1 DB.**

**Option B: HTTP Fallback (The Standard Approach)**
`AggregatorService` implements `IFallbackPermissionProvider` by calling the API through HTTP.

Create class `HttpFallbackProvider.cs` in `AggregatorService`:

```csharp
public class HttpFallbackProvider : IFallbackPermissionProvider
{
    private readonly IHttpClientFactory _httpClientFactory;
    
    public HttpFallbackProvider(IHttpClientFactory httpClientFactory){...}

    public async Task<List<PermissionCacheDto>?> GetPermissionsFallbackAsync(string email)
    {
        var client = _httpClientFactory.CreateClient("AuthService");
        
        // Call a private AuthService API (for example, GET /api/v1/auth/fallback-permissions?email=...)
        // This AuthService API queries the DB for permissions and returns them
        var response = await client.GetFromJsonAsync<List<PermissionCacheDto>>($"/api/v1/internal/permissions?email={email}");
        
        return response;
    }
}
```

Initialize it in Aggregator's `Program.cs`:
```csharp
builder.Services.AddScoped<IFallbackPermissionProvider, HttpFallbackProvider>();
```

## Summary
The **"Redis Try-catch > Intermediate Interface > Practical Implementation"** mechanism follows SOLID principles, allowing the system to avoid 500 errors when Redis fails and giving you flexibility in choosing the fallback method (querying the DB directly or making an internal HTTP call).

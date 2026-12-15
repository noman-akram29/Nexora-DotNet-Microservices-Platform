using AuthService.Models;
using AuthService.Data;
using Microsoft.EntityFrameworkCore;
using CommonService.Events;
using MassTransit;

namespace AuthService.Data;

public static class AuthBootstrapper
{
    private static readonly (string Name, string Path, string Method, string Module)[] Permissions =
    [
        ("View profile", "/api/v1/profile", "GET", "PROFILE"),
        ("Update profile", "/api/v1/profile", "PUT", "PROFILE"),
        ("View orders", "/api/v1/orders", "GET", "ORDER"),
        ("Create orders", "/api/v1/orders", "POST", "ORDER"),

        ("View customers", "/api/v1/customers", "GET", "CUSTOMER"),
        ("Create customers", "/api/v1/customers", "POST", "CUSTOMER"),
        ("View customer", "/api/v1/customers/{id}", "GET", "CUSTOMER"),
        ("Update customer", "/api/v1/customers/{id}", "PUT", "CUSTOMER"),
        ("Delete customer", "/api/v1/customers/{id}", "DELETE", "CUSTOMER"),
        ("View customer profile", "/api/v1/customers/{id}/profile", "GET", "CUSTOMER"),
        ("Update customer profile", "/api/v1/customers/{id}/profile", "PUT", "CUSTOMER"),
        ("Update customer status", "/api/v1/customers/{id}/status", "PATCH", "CUSTOMER"),

        ("View order", "/api/v1/orders/{id}", "GET", "ORDER"),
        ("Update order status", "/api/v1/orders/{id}/status", "PUT", "ORDER"),

        ("View payments", "/api/v1/payments", "GET", "PAYMENT"),
        ("Create payment", "/api/v1/payments", "POST", "PAYMENT"),
        ("View payment", "/api/v1/payments/{id}", "GET", "PAYMENT"),
        ("View order payment", "/api/v1/payments/by-order/{orderId}", "GET", "PAYMENT"),
        ("Confirm payment", "/api/v1/payments/{id}/confirm", "PUT", "PAYMENT"),
        ("Refund payment", "/api/v1/payments/{id}/refund", "POST", "PAYMENT"),

        ("View products", "/api/v1/products", "GET", "PRODUCT"),
        ("Create products", "/api/v1/products", "POST", "PRODUCT"),
        ("View product", "/api/v1/products/{id}", "GET", "PRODUCT"),
        ("Update product", "/api/v1/products/{id}", "PUT", "PRODUCT"),
        ("Delete product", "/api/v1/products/{id}", "DELETE", "PRODUCT"),
        ("Update product status", "/api/v1/products/{id}/status", "PATCH", "PRODUCT"),
        ("Restore product", "/api/v1/products/{id}/restore", "PATCH", "PRODUCT"),

        ("View categories", "/api/v1/categories", "GET", "PRODUCT"),
        ("Create categories", "/api/v1/categories", "POST", "PRODUCT"),
        ("View category", "/api/v1/categories/{id}", "GET", "PRODUCT"),
        ("Update category", "/api/v1/categories/{id}", "PUT", "PRODUCT"),
        ("Delete category", "/api/v1/categories/{id}", "DELETE", "PRODUCT"),
        ("Restore category", "/api/v1/categories/{id}/restore", "PATCH", "PRODUCT"),
        ("View category dropdown", "/api/v1/categories/dropdown", "GET", "PRODUCT"),

        ("Upload media", "/api/v1/media/upload", "POST", "MEDIA"),
        ("Upload multiple media", "/api/v1/media/upload-multiple", "POST", "MEDIA"),

        ("View reports", "/api/v1/reports", "GET", "REPORT"),
        ("View report dashboard", "/api/v1/reports/dashboard", "GET", "REPORT"),
        ("View revenue report", "/api/v1/reports/revenue", "GET", "REPORT"),
        ("View stock snapshots", "/api/v1/reports/stock-snapshots", "GET", "REPORT"),
        ("View low stock", "/api/v1/reports/stock-snapshots/low-stock", "GET", "REPORT"),
        ("View top selling", "/api/v1/reports/stock-snapshots/top-selling", "GET", "REPORT"),

        ("View admin products page", "/api/v1/admin/products-page", "GET", "ADMIN"),
        ("View admin accounts page", "/api/v1/admin/accounts-page", "GET", "ADMIN"),
        ("View admin roles page", "/api/v1/admin/roles-page", "GET", "ADMIN"),

        ("View auth account", "/api/v1/auth/account", "GET", "AUTH"),
        ("Update auth email", "/api/v1/auth/email", "PUT", "AUTH"),
        ("Logout", "/api/v1/auth/logout", "POST", "AUTH"),
        ("Change password", "/api/v1/auth/change-password", "PATCH", "AUTH"),

        ("View roles", "/api/v1/roles", "GET", "ROLE"),
        ("View role dropdown", "/api/v1/roles/dropdown", "GET", "ROLE"),
        ("View role", "/api/v1/roles/{id}", "GET", "ROLE"),
        ("Create role", "/api/v1/roles", "POST", "ROLE"),
        ("Update role", "/api/v1/roles/{id}", "PUT", "ROLE"),
        ("Delete role", "/api/v1/roles/{id}", "DELETE", "ROLE"),

        ("View permissions", "/api/v1/permissions", "GET", "PERMISSION"),
        ("View permission dropdown", "/api/v1/permissions/dropdown", "GET", "PERMISSION"),
        ("View permission", "/api/v1/permissions/{id}", "GET", "PERMISSION"),
        ("Create permission", "/api/v1/permissions", "POST", "PERMISSION"),
        ("Update permission", "/api/v1/permissions/{id}", "PUT", "PERMISSION"),
        ("Delete permission", "/api/v1/permissions/{id}", "DELETE", "PERMISSION"),

        ("View users", "/api/v1/users", "GET", "USER"),
        ("View user", "/api/v1/users/{id}", "GET", "USER"),
        ("Create user", "/api/v1/users", "POST", "USER"),
        ("Update user", "/api/v1/users/{id}", "PUT", "USER"),
        ("Delete user", "/api/v1/users/{id}", "DELETE", "USER"),
        ("Reset user password", "/api/v1/users/{id}/reset-password", "PATCH", "USER")
    ];

    public static async Task SeedAsync(AuthDbContext db, IConfiguration configuration, IPublishEndpoint publishEndpoint)
    {
        await db.Database.CanConnectAsync();

        await using var transaction = await db.Database.BeginTransactionAsync();

        var adminRole = await db.Roles.Include(r => r.Permissions)
            .FirstOrDefaultAsync(r => r.Name == "ADMIN");

        if (adminRole == null)
        {
            adminRole = new Role
            {
                Id = Guid.NewGuid(),
                Name = "ADMIN",
                Description = "Nexora system administrator",
                IsActive = true
            };
            db.Roles.Add(adminRole);
        }

        var userRole = await db.Roles.Include(r => r.Permissions)
            .FirstOrDefaultAsync(r => r.Name == "USER");

        if (userRole == null)
        {
            userRole = new Role
            {
                Id = Guid.NewGuid(),
                Name = "USER",
                Description = "Nexora standard customer",
                IsActive = true
            };
            db.Roles.Add(userRole);
        }

        var existingPermissions = await db.Permissions.ToListAsync();

        foreach (var item in Permissions)
        {
            var permission = existingPermissions.FirstOrDefault(p =>
                p.ApiPath == item.Path && p.Method == item.Method);

            if (permission == null)
            {
                permission = new Permission
                {
                    Id = Guid.NewGuid(),
                    Name = item.Name,
                    ApiPath = item.Path,
                    Method = item.Method,
                    Module = item.Module,
                    CreatedAt = DateTime.UtcNow
                };
                db.Permissions.Add(permission);
                existingPermissions.Add(permission);
            }

            // ADMIN receives all seeded protected API permissions.
            if (!adminRole.Permissions.Any(p =>
                p.ApiPath == item.Path && p.Method == item.Method))
                adminRole.Permissions.Add(permission);

            // USER receives only profile and order permissions.
            if (item.Module == "PROFILE" || item.Module == "ORDER" &&
                (item.Path == "/api/v1/orders" || item.Path == "/api/v1/orders/{id}"))
            {
                if (!userRole.Permissions.Any(p =>
                    p.ApiPath == item.Path && p.Method == item.Method))
                    userRole.Permissions.Add(permission);
            }
        }

        var adminEmail = configuration["NEXORA_ADMIN_EMAIL"]?.Trim();
        var adminPassword = configuration["NEXORA_ADMIN_PASSWORD"];

        var existingAdmin = await db.Users
            .FirstOrDefaultAsync(u => u.Email == adminEmail);

        if (existingAdmin != null && existingAdmin.RoleId != adminRole.Id)
            throw new InvalidOperationException(
                "NEXORA_ADMIN_EMAIL already belongs to a non-admin account. Bootstrap stopped.");

        var anyAdmin = await db.Users.AnyAsync(u => u.RoleId == adminRole.Id);

        AppUser? newlyCreatedAdmin = null;

        if (!anyAdmin)
        {
            if (string.IsNullOrWhiteSpace(adminEmail) ||
                string.IsNullOrWhiteSpace(adminPassword))
                throw new InvalidOperationException(
                    "Initial ADMIN account missing. Configure NEXORA_ADMIN_EMAIL and NEXORA_ADMIN_PASSWORD.");

            if (existingAdmin != null)
                throw new InvalidOperationException(
                    "Configured admin account exists but is not assigned to the ADMIN role.");

            var username = adminEmail.Split('@')[0];

            newlyCreatedAdmin = new AppUser
            {
                Id = Guid.NewGuid(),
                Username = username,
                Email = adminEmail,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPassword),
                IsActive = true,
                IsEmailVerified = true,
                CreatedAt = DateTime.UtcNow,
                RoleId = adminRole.Id
            };
            db.Users.Add(newlyCreatedAdmin);
        }

        // Re-publish the bootstrap admin identities on every AuthService start.
        // The EF bus outbox stores these events in this same transaction; the
        // CustomerService consumer is idempotent, so this also repairs profiles
        // when the original registration event was missed or the profile was absent.
        var adminUsers = await db.Users
            .Where(u => u.RoleId == adminRole.Id)
            .ToListAsync();

        if (newlyCreatedAdmin != null && adminUsers.All(u => u.Id != newlyCreatedAdmin.Id))
            adminUsers.Add(newlyCreatedAdmin);

        foreach (var adminUser in adminUsers)
        {
            await publishEndpoint.Publish(new UserRegisteredEvent
            {
                UserId = adminUser.Id,
                Username = adminUser.Username,
                Email = adminUser.Email,
                RegisteredAt = adminUser.CreatedAt
            });
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }
}

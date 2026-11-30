using AuthService.Models;
using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Data;

public class AuthDbContext : DbContext
{
    public AuthDbContext(DbContextOptions<AuthDbContext> options) : base(options) { }

    public DbSet<AppUser> Users { get; set; }
    public DbSet<Role> Roles { get; set; }
    public DbSet<Permission> Permissions { get; set; }

    // ── MassTransit Outbox Tables ──────────────────────────────────────────────
    // Table for temporarily storing events that cannot be published to RabbitMQ (Outbox)
    public DbSet<OutboxMessage> OutboxMessages { get; set; }
    // Table for tracking the Outbox status of each task
    public DbSet<OutboxState> OutboxStates { get; set; }
    // Table for ensuring idempotency on the Consumer Service side (prevents receiving the same event twice)
    public DbSet<InboxState> InboxStates { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // AppUser — Many-to-One relationship with Role
        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Email).IsUnique().HasDatabaseName("IX_Users_Email");
            entity.HasIndex(e => e.Username).HasDatabaseName("IX_Users_Username");
            entity.HasIndex(e => e.RoleId).HasDatabaseName("IX_Users_RoleId");

            entity.HasOne(u => u.Role)
                  .WithMany(r => r.Users)
                  .HasForeignKey(u => u.RoleId)
                  .OnDelete(DeleteBehavior.SetNull); // Deleting a Role does not delete the User
        });

        // Role — Many-to-Many relationship with Permission (automatically generated join table)
        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Name).IsUnique().HasDatabaseName("IX_Roles_Name");

            entity.HasMany(r => r.Permissions)
                  .WithMany(p => p.Roles)
                  .UsingEntity(j => j.ToTable("RolePermissions")); // Join table
        });

        // Permission
        modelBuilder.Entity<Permission>(entity =>
        {
            entity.HasKey(e => e.Id);
            // Composite unique index: the same path + method combination can exist only once
            entity.HasIndex(e => new { e.ApiPath, e.Method })
                  .IsUnique()
                  .HasDatabaseName("IX_Permissions_Path_Method");
        });

        // ── Map MassTransit Outbox Tables ──────────────────────────────────────
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}
using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.EntityFrameworkCore;
using PaymentService.Models;

namespace PaymentService.Data;

public class PaymentDbContext : DbContext
{
    public PaymentDbContext(DbContextOptions<PaymentDbContext> options) : base(options) { }

    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();

    // MassTransit transactional outbox / inbox
    public DbSet<OutboxMessage> OutboxMessages { get; set; }
    public DbSet<OutboxState> OutboxStates { get; set; }
    public DbSet<InboxState> InboxStates { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<PaymentTransaction>(entity =>
        {
            entity.HasKey(e => e.Id);

            // Indexes for fast queries by OrderId and Status
            entity.HasIndex(e => e.OrderId).IsUnique().HasDatabaseName("UX_PaymentTransactions_OrderId");
            entity.HasIndex(e => e.CustomerId);
            entity.HasIndex(e => e.Status);
            entity.HasIndex(e => e.Method);
            entity.HasIndex(e => e.GatewayTransactionId);
            entity.HasIndex(e => e.PaidAt);

            // Composite index to find transactions by order + status
            entity.HasIndex(e => new { e.OrderId, e.Status });
            entity.HasIndex(e => new { e.Status, e.PaidAt });

            // Decimal precision for currency
            entity.Property(e => e.Amount).HasPrecision(18, 2);
            entity.Property(e => e.RefundedAmount).HasPrecision(18, 2);

            // Enum → smallint to save storage
            entity.Property(e => e.Method).HasConversion<short>();
            entity.Property(e => e.Status).HasConversion<short>();
        });

        // Map MassTransit Outbox / Inbox tables
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}

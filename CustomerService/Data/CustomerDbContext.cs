using CustomerService.Models;
using Microsoft.EntityFrameworkCore;

namespace CustomerService.Data;

public class CustomerDbContext : DbContext
{
    public CustomerDbContext(DbContextOptions<CustomerDbContext> options) : base(options) { }

    public DbSet<Customer> Customers { get; set; }
    public DbSet<DebtTransaction> DebtTransactions { get; set; }
    public DbSet<CustomerOrderSpend> CustomerOrderSpends { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.TotalSpent).HasColumnType("decimal(18,2)");
            entity.Property(e => e.DebtAmount).HasColumnType("decimal(18,2)");

            // Global query filter: automatically remove records that have been soft deleted
            entity.HasQueryFilter(e => !e.IsDeleted);

            // ===== INDEXES =====
            entity.HasIndex(e => e.Phone)
                  .HasDatabaseName("IX_Customers_Phone");

            entity.HasIndex(e => e.Email)
                  .HasDatabaseName("IX_Customers_Email");

            entity.HasIndex(e => e.FullName)
                  .HasDatabaseName("IX_Customers_FullName");

            entity.HasIndex(e => e.Status)
                  .HasDatabaseName("IX_Customers_Status");

            entity.HasIndex(e => e.CreatedAt)
                  .HasDatabaseName("IX_Customers_CreatedAt");

            entity.HasIndex(e => e.IsDeleted)
                  .HasDatabaseName("IX_Customers_IsDeleted");

            // Composite: Most common filter (Status + CreatedAt)
            entity.HasIndex(e => new { e.Status, e.CreatedAt })
                  .HasDatabaseName("IX_Customers_Status_CreatedAt");
        });

        // ===== DEBT TRANSACTION =====
        modelBuilder.Entity<DebtTransaction>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Amount).HasColumnType("decimal(18,2)");

            // FK â†’ Customer (Deleting Customer does not delete transaction history)
            entity.HasOne(e => e.Customer)
                  .WithMany(c => c.DebtTransactions)
                  .HasForeignKey(e => e.CustomerId)
                  .OnDelete(DeleteBehavior.Restrict);

            // ===== INDEXES =====
            // Main index: get a customer's history, sorted by time
            entity.HasIndex(e => new { e.CustomerId, e.CreatedAt })
                  .HasDatabaseName("IX_DebtTransactions_CustomerId_CreatedAt");

            // Index supporting query: Filter by transaction type
            entity.HasIndex(e => e.Type)
                  .HasDatabaseName("IX_DebtTransactions_Type");

            // Supporting index: Find the original transaction from the order
            entity.HasIndex(e => e.ReferenceOrderId)
                  .HasDatabaseName("IX_DebtTransactions_ReferenceOrderId");
        });
        modelBuilder.Entity<CustomerOrderSpend>(entity =>
        {
            entity.HasKey(e => e.OrderId);
            entity.Property(e => e.Amount).HasColumnType("decimal(18,2)");
            entity.Property(e => e.UpdatedAt).IsRequired();
            entity.HasIndex(e => e.CustomerId)
                  .HasDatabaseName("IX_CustomerOrderSpends_CustomerId");
        });
    }
}

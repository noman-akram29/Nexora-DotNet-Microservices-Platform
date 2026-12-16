using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.EntityFrameworkCore;
using ProductService.Models;

namespace ProductService.Data;

public class ProductDbContext : DbContext
{
    public ProductDbContext(DbContextOptions<ProductDbContext> options) : base(options) { }

    public DbSet<Product> Products { get; set; }
    public DbSet<Category> Categories { get; set; }
    public DbSet<InventoryTransaction> InventoryTransactions { get; set; }

    // MassTransit transactional outbox / inbox
    public DbSet<OutboxMessage> OutboxMessages { get; set; }
    public DbSet<OutboxState> OutboxStates { get; set; }
    public DbSet<InboxState> InboxStates { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ===== CATEGORY =====
        modelBuilder.Entity<Category>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.HasIndex(e => e.Name)
                .IsUnique()
                .HasDatabaseName("IX_Categories_Name");

            entity.HasIndex(e => e.IsDeleted)
                .HasDatabaseName("IX_Categories_IsDeleted");
            // Do not use HasQueryFilter — Specification handles filtering includeDeleted
        });

        // ===== PRODUCT =====
        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.CostPrice).HasColumnType("decimal(18,2)");
            entity.Property(e => e.Price).HasColumnType("decimal(18,2)");

            // Save List<string> as JSON in a text column
            entity.Property(e => e.ImageUrls)
                .HasConversion(
                    v => System.Text.Json.JsonSerializer.Serialize(v, (System.Text.Json.JsonSerializerOptions?)null),
                    v => System.Text.Json.JsonSerializer.Deserialize<List<string>>(v, (System.Text.Json.JsonSerializerOptions?)null) ?? new List<string>(),
                    new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<List<string>>(
                        (c1, c2) => c1!.SequenceEqual(c2!),
                        c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
                        c => c.ToList()));

            // Do not use HasQueryFilter — ProductFilterSpec handles filtering includeDeleted
            // Admin sends includeDeleted=true → see all, User defaults to false → only see active

            // Product → Category relationship
            entity.HasOne(e => e.Category)
                .WithMany(c => c.Products)
                .HasForeignKey(e => e.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            // ===== INDEXES =====
            entity.HasIndex(e => e.SKU)
                .IsUnique()
                .HasDatabaseName("IX_Products_SKU");

            entity.HasIndex(e => e.Name)
                .HasDatabaseName("IX_Products_Name");

            entity.HasIndex(e => e.CategoryId)
                .HasDatabaseName("IX_Products_CategoryId");

            entity.HasIndex(e => e.Status)
                .HasDatabaseName("IX_Products_Status");

            entity.HasIndex(e => e.StockQuantity)
                .HasDatabaseName("IX_Products_StockQuantity");

            entity.HasIndex(e => e.CreatedAt)
                .HasDatabaseName("IX_Products_CreatedAt");

            entity.HasIndex(e => e.IsDeleted)
                .HasDatabaseName("IX_Products_IsDeleted");

            // Composite: most popular filter (Status + CategoryId)
            entity.HasIndex(e => new { e.Status, e.CategoryId })
                .HasDatabaseName("IX_Products_Status_CategoryId");

            // Composite: Inventory report (IsDeleted + StockQuantity)
            entity.HasIndex(e => new { e.IsDeleted, e.StockQuantity })
                .HasDatabaseName("IX_Products_IsDeleted_StockQuantity");
        });

        // ===== INVENTORY TRANSACTION =====
        modelBuilder.Entity<InventoryTransaction>(entity =>
        {
            entity.HasKey(e => e.Id);

            // Global query filter: consistent with Product's filter
            // → Normally does not show transactions of Products that have been soft deleted
            // → Use .IgnoreQueryFilters() when a full admin report is needed
            entity.HasQueryFilter(e => !e.Product!.IsDeleted);

            // FK → Product (Deleting Product does not delete inventory history)
            entity.HasOne(e => e.Product)
                .WithMany(p => p.InventoryTransactions)
                .HasForeignKey(e => e.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            // ===== INDEXES =====
            // Main index: get the inventory history of a product, sorted by time
            entity.HasIndex(e => new { e.ProductId, e.CreatedAt })
                .HasDatabaseName("IX_InventoryTransactions_ProductId_CreatedAt");

            // Support index: Filter by transaction type
            entity.HasIndex(e => e.Type)
                .HasDatabaseName("IX_InventoryTransactions_Type");

            // Support index: Find original transaction from order
            entity.HasIndex(e => e.ReferenceOrderId)
                .HasDatabaseName("IX_InventoryTransactions_ReferenceOrderId");
        });

        // Map MassTransit Outbox / Inbox tables
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}


using ProductOrder.Infrastructure.Configurations;
using Microsoft.EntityFrameworkCore;
using ProductOrder.Domain.Entities;

namespace ProductOrder.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();
    public DbSet<PaymentAttempt> PaymentAttempts => Set<PaymentAttempt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfiguration(new ProductConfiguration());

        // Decimal precision
        modelBuilder.Entity<Order>()
            .Property(x => x.TotalAmount)
            .HasPrecision(18, 2);

        modelBuilder.Entity<OrderItem>()
            .Property(x => x.UnitPrice)
            .HasPrecision(18, 2);

        modelBuilder.Entity<PaymentAttempt>()
            .Property(x => x.Amount)
            .HasPrecision(18, 2);

        modelBuilder.Entity<IdempotencyRecord>()
            .HasIndex(x => x.Key)
            .HasDatabaseName("UX_IdempotencyRecords_Key")
            .IsUnique();

        modelBuilder.Entity<IdempotencyRecord>()
            .Property(x => x.Key)
            .HasMaxLength(100)
            .IsRequired();

        modelBuilder.Entity<IdempotencyRecord>()
            .Property(x => x.RequestHash)
            .HasMaxLength(64)
            .IsRequired();

        modelBuilder.Entity<Order>()
            .HasMany(x => x.OrderItems)
            .WithOne(x => x.Order)
            .HasForeignKey(x => x.OrderId);

        modelBuilder.Entity<PaymentAttempt>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.IdempotencyKey)
                .HasMaxLength(100)
                .IsRequired();

            entity.HasIndex(x => x.IdempotencyKey)
                .IsUnique();

            entity.HasIndex(x => x.OrderId);
        });
    }
}

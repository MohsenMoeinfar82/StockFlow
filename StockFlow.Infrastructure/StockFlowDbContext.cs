using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StockFlow;
using StockFlow.Domain;

public class StockFlowDbContext : DbContext
{
    public StockFlowDbContext(DbContextOptions<StockFlowDbContext> options)
        : base(options)
    {
    }

    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();
    internal DbSet<StockFlowUser> Users => Set<StockFlowUser>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>()
            .HasData(new Product(1, "Keyboard", 45.50m, 10));

        var orders = modelBuilder.Entity<Order>();
        orders.Property(order => order.Status).HasConversion<string>();
        orders.Property(order => order.ExpiresAtUtc).HasConversion(
            new ValueConverter<DateTime, long>(value => value.Ticks, value => new DateTime(value, DateTimeKind.Utc)));
        orders.HasIndex(order => new { order.Status, order.ExpiresAtUtc });
        orders.HasOne<StockFlowUser>()
            .WithMany()
            .HasForeignKey(order => order.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
        orders.HasMany(order => order.Items)
            .WithOne()
            .HasForeignKey("OrderId")
            .IsRequired();
        orders.Navigation(order => order.Items)
            .HasField("_items")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        var items = modelBuilder.Entity<OrderItem>();
        items.ToTable("OrderItems");
        items.HasKey("OrderId", nameof(OrderItem.ProductId));
        items.HasOne<Product>()
            .WithMany()
            .HasForeignKey(item => item.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        var users = modelBuilder.Entity<StockFlowUser>();
        users.ToTable("Users");
        users.HasIndex(user => user.NormalizedUsername).IsUnique();
    }
}

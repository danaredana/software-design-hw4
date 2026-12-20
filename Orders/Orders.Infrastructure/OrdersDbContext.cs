using Messaging;
using Microsoft.EntityFrameworkCore;
using Orders.Entities;

namespace Orders.Infrastructure;

public class OrdersDbContext(DbContextOptions<OrdersDbContext> options) : OutboxDbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        var order = model.Entity<Order>();
        order.ToTable("orders", table =>
        {
            table.HasCheckConstraint("orders_amount_check", "amount > 0");
            table.HasCheckConstraint("orders_status_check", "status IN ('NEW','FINISHED','CANCELLED')");
        });
        order.HasKey(x => x.Id).HasName("orders_pkey");
        order.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        order.Property(x => x.UserId).HasColumnName("user_id");
        order.Property(x => x.Amount).HasColumnName("amount").HasPrecision(18, 2);
        order.Property(x => x.Description).HasColumnName("description");
        order.Property(x => x.Status).HasColumnName("status");
        order.Property<DateTime>("CreatedAt").HasColumnName("created_at").HasDefaultValueSql("now()");
        order.HasIndex("UserId", "CreatedAt").IsDescending(false, true).HasDatabaseName("orders_by_user");
    }
}

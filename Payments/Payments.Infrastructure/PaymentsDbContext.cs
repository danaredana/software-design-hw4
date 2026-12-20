using Messaging;
using Microsoft.EntityFrameworkCore;
using Payments.Entities;

namespace Payments.Infrastructure;

public class PaymentsDbContext(DbContextOptions<PaymentsDbContext> options) : OutboxDbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<PaymentResult> PaymentResults => Set<PaymentResult>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        var account = model.Entity<Account>();
        account.ToTable("accounts", table => table.HasCheckConstraint("accounts_balance_check", "balance >= 0"));
        account.HasKey(x => x.UserId).HasName("accounts_pkey");
        account.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedNever();
        account.Property(x => x.Balance).HasColumnName("balance").HasDefaultValue(0m);

        var inbox = model.Entity<InboxEntry>();
        inbox.ToTable("inbox");
        inbox.HasKey(x => x.MessageId).HasName("inbox_pkey");
        inbox.Property(x => x.MessageId).HasColumnName("message_id").ValueGeneratedNever();

        var result = model.Entity<PaymentResult>();
        result.ToTable("payment_results");
        result.HasKey(x => x.OrderId).HasName("payment_results_pkey");
        result.Property(x => x.OrderId).HasColumnName("order_id").ValueGeneratedNever();
        result.Property(x => x.Paid).HasColumnName("paid");
    }
}

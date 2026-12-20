using Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Payments.UseCases;

namespace Payments.Infrastructure;

public class PaymentTransaction(PaymentsDbContext db, IDbContextTransaction transaction) : IPaymentTransaction
{
    public async Task<bool> RegisterMessage(Guid messageId, CancellationToken token) =>
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO inbox(message_id) VALUES ({messageId}) ON CONFLICT DO NOTHING", token) == 1;

    public async Task<bool> ReserveOrder(Guid orderId, CancellationToken token) =>
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO payment_results(order_id,paid) VALUES ({orderId},false) ON CONFLICT DO NOTHING", token) == 1;

    public async Task<bool> Debit(Guid userId, decimal amount, CancellationToken token) =>
        await db.Accounts.Where(a => a.UserId == userId && a.Balance >= amount)
            .ExecuteUpdateAsync(set => set.SetProperty(a => a.Balance, a => a.Balance - amount), token) == 1;

    public async Task SaveResult(Guid orderId, bool paid, CancellationToken token)
    {
        if (paid)
            await db.PaymentResults.Where(p => p.OrderId == orderId)
                .ExecuteUpdateAsync(set => set.SetProperty(p => p.Paid, true), token);

        db.Enqueue(new PaymentCompleted(orderId, paid));
        await db.SaveChangesAsync(token);
    }

    public Task Commit(CancellationToken token) => transaction.CommitAsync(token);

    public ValueTask DisposeAsync() => transaction.DisposeAsync();
}

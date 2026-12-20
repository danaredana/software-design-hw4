using System.Text.Json;
using Messaging;
using Microsoft.EntityFrameworkCore;
using Payments.Infrastructure;

namespace Payments.UseCases;

public class ProcessPayment(PaymentsDbContext db) : IEventProcessor
{
    public async Task Apply(Guid messageId, string payload, CancellationToken token)
    {
        var request = JsonSerializer.Deserialize<PaymentRequested>(payload) ?? throw new JsonException();
        if (request.Amount <= 0) throw new JsonException("Invalid payment amount");

        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var received = await db.Database.ExecuteSqlAsync(
            $"INSERT INTO inbox(message_id) VALUES ({messageId}) ON CONFLICT DO NOTHING", token);
        if (received == 1)
        {
            var reserved = await db.Database.ExecuteSqlAsync(
                $"INSERT INTO payment_results(order_id,paid) VALUES ({request.OrderId},false) ON CONFLICT DO NOTHING", token);
            if (reserved == 1) await Pay(request, token);
        }
        await transaction.CommitAsync(token);
    }

    private async Task Pay(PaymentRequested request, CancellationToken token)
    {
        var debited = await db.Accounts
            .Where(a => a.UserId == request.UserId && a.Balance >= request.Amount)
            .ExecuteUpdateAsync(set => set.SetProperty(a => a.Balance, a => a.Balance - request.Amount), token);
        var paid = debited == 1;
        if (paid)
            await db.PaymentResults.Where(p => p.OrderId == request.OrderId)
                .ExecuteUpdateAsync(set => set.SetProperty(p => p.Paid, true), token);

        db.Enqueue(new PaymentCompleted(request.OrderId, paid));
        await db.SaveChangesAsync(token);
    }
}

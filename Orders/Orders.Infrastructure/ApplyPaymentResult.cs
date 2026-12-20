using System.Text.Json;
using Messaging;
using Microsoft.EntityFrameworkCore;

namespace Orders.Infrastructure;

public class ApplyPaymentResult(OrdersDbContext db) : IEventProcessor
{
    public async Task Apply(Guid messageId, string payload, CancellationToken token)
    {
        var result = JsonSerializer.Deserialize<PaymentCompleted>(payload) ?? throw new JsonException();
        await db.Orders.Where(o => o.Id == result.OrderId && o.Status == "NEW")
            .ExecuteUpdateAsync(set => set.SetProperty(o => o.Status, result.Paid ? "FINISHED" : "CANCELLED"), token);
    }
}

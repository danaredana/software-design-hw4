using System.Text.Json;
using Contracts;
using Messaging;
using Orders.UseCases;

namespace Orders.Infrastructure;

public class PaymentResultConsumer(ApplyPaymentResult apply) : IEventProcessor
{
    public Task Apply(Guid messageId, string payload, CancellationToken token)
    {
        var result = JsonSerializer.Deserialize<PaymentCompleted>(payload)
            ?? throw new InvalidMessageException("Payment result is null");
        if (result.OrderId == Guid.Empty)
            throw new InvalidMessageException("OrderId is empty");

        return apply.Execute(result, token);
    }
}

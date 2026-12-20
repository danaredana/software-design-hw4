using System.Text.Json;
using Contracts;
using Messaging;
using Payments.UseCases;

namespace Payments.Infrastructure;

public class PaymentRequestConsumer(ProcessPayment process) : IEventProcessor
{
    public Task Apply(Guid messageId, string payload, CancellationToken token)
    {
        var request = JsonSerializer.Deserialize<PaymentRequested>(payload)
            ?? throw new InvalidMessageException("Payment request is null");
        if (request.OrderId == Guid.Empty)
            throw new InvalidMessageException("OrderId is empty");
        if (request.Amount <= 0 || request.Amount > 9999999999999999.99m
            || decimal.Round(request.Amount, 2) != request.Amount)
            throw new InvalidMessageException("Invalid payment amount");

        return process.Execute(messageId, request, token);
    }
}

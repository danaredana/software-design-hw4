using Contracts;

namespace Payments.UseCases;

public class ProcessPayment(IPaymentRepository payments)
{
    public async Task Execute(Guid messageId, PaymentRequested request, CancellationToken token)
    {
        await using var transaction = await payments.Begin(token);
        if (await transaction.RegisterMessage(messageId, token)
            && await transaction.ReserveOrder(request.OrderId, token))
        {
            var paid = await transaction.Debit(request.UserId, request.Amount, token);
            await transaction.SaveResult(request.OrderId, paid, token);
        }
        await transaction.Commit(token);
    }
}

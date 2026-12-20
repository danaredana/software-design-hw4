using Contracts;

namespace Orders.UseCases;

public class ApplyPaymentResult(IOrderRepository orders)
{
    public Task Execute(PaymentCompleted result, CancellationToken token) =>
        orders.ApplyPaymentResult(result.OrderId, result.Paid, token);
}

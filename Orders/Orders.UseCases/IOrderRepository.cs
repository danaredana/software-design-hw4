using Orders.Entities;

namespace Orders.UseCases;

public interface IOrderRepository
{
    Task Add(Order order, CancellationToken token);
    Task<List<Order>> List(Guid user, CancellationToken token);
    Task<Order?> Get(Guid user, Guid id, CancellationToken token);
    Task ApplyPaymentResult(Guid id, bool paid, CancellationToken token);
}

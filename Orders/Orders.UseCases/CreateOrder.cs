using Orders.Entities;

namespace Orders.UseCases;

public class CreateOrder(IOrderRepository orders)
{
    public async Task<Order> Execute(Guid user, decimal amount, string description, CancellationToken token)
    {
        var order = new Order(Guid.NewGuid(), user, amount, description, "NEW");
        await orders.Add(order, token);
        return order;
    }
}

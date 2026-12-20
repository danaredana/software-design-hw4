using Messaging;
using Orders.Entities;
using Orders.Infrastructure;

namespace Orders.UseCases;

public class CreateOrder(OrdersDbContext db)
{
    public async Task<Order> Execute(Guid user, decimal amount, string description, CancellationToken token)
    {
        var order = new Order(Guid.NewGuid(), user, amount, description, "NEW");
        db.Orders.Add(order);
        db.Enqueue(new PaymentRequested(order.Id, user, amount));
        await db.SaveChangesAsync(token);
        return order;
    }
}

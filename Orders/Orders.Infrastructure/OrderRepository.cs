using Contracts;
using Microsoft.EntityFrameworkCore;
using Orders.Entities;
using Orders.UseCases;

namespace Orders.Infrastructure;

public class OrderRepository(OrdersDbContext db) : IOrderRepository
{
    public async Task Add(Order order, CancellationToken token)
    {
        db.Orders.Add(order);
        db.Enqueue(new PaymentRequested(order.Id, order.UserId, order.Amount));
        await db.SaveChangesAsync(token);
    }

    public Task<List<Order>> List(Guid user, CancellationToken token) =>
        db.Orders.AsNoTracking().Where(o => o.UserId == user)
            .OrderByDescending(o => EF.Property<DateTime>(o, "CreatedAt"))
            .ThenBy(o => o.Id).ToListAsync(token);

    public Task<Order?> Get(Guid user, Guid id, CancellationToken token) =>
        db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.UserId == user && o.Id == id, token);

    public async Task ApplyPaymentResult(Guid id, bool paid, CancellationToken token)
    {
        await db.Orders.Where(o => o.Id == id && o.Status == "NEW")
            .ExecuteUpdateAsync(set => set.SetProperty(o => o.Status, paid ? "FINISHED" : "CANCELLED"), token);
    }
}

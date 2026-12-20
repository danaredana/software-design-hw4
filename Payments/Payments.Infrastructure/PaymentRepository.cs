using Microsoft.EntityFrameworkCore;
using Payments.UseCases;

namespace Payments.Infrastructure;

public class PaymentRepository(PaymentsDbContext db) : IPaymentRepository
{
    public async Task<IPaymentTransaction> Begin(CancellationToken token) =>
        new PaymentTransaction(db, await db.Database.BeginTransactionAsync(token));
}

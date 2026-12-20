using Microsoft.EntityFrameworkCore;
using Payments.Entities;
using Payments.UseCases;

namespace Payments.Infrastructure;

public class AccountRepository(PaymentsDbContext db) : IAccountRepository
{
    public async Task<bool> Create(Guid user, CancellationToken token) =>
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO accounts(user_id) VALUES ({user}) ON CONFLICT DO NOTHING", token) == 1;

    public async Task<Account?> TopUp(Guid user, decimal amount, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var account = db.Accounts.Where(a => a.UserId == user);
        var updated = await account.ExecuteUpdateAsync(
            set => set.SetProperty(a => a.Balance, a => a.Balance + amount), token);
        if (updated == 0) return null;
        var result = await account.AsNoTracking().SingleAsync(token);
        await transaction.CommitAsync(token);
        return result;
    }

    public Task<Account?> Get(Guid user, CancellationToken token) =>
        db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.UserId == user, token);
}

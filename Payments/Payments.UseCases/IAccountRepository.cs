using Payments.Entities;

namespace Payments.UseCases;

public interface IAccountRepository
{
    Task<bool> Create(Guid user, CancellationToken token);
    Task<Account?> TopUp(Guid user, decimal amount, CancellationToken token);
    Task<Account?> Get(Guid user, CancellationToken token);
}

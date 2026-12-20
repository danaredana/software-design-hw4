namespace Payments.UseCases;

public interface IPaymentRepository
{
    Task<IPaymentTransaction> Begin(CancellationToken token);
}

public interface IPaymentTransaction : IAsyncDisposable
{
    Task<bool> RegisterMessage(Guid messageId, CancellationToken token);
    Task<bool> ReserveOrder(Guid orderId, CancellationToken token);
    Task<bool> Debit(Guid userId, decimal amount, CancellationToken token);
    Task SaveResult(Guid orderId, bool paid, CancellationToken token);
    Task Commit(CancellationToken token);
}

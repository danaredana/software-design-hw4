namespace Messaging;

public record PaymentRequested(Guid OrderId, Guid UserId, decimal Amount);
public record PaymentCompleted(Guid OrderId, bool Paid);

public interface IEventProcessor
{
    Task Apply(Guid messageId, string payload, CancellationToken token);
}

public record Topics(string Incoming, string Outgoing, string Group);

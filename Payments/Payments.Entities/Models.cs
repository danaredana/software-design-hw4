namespace Payments.Entities;

public record Account(Guid UserId, decimal Balance);
public record InboxEntry(Guid MessageId);
public record PaymentResult(Guid OrderId, bool Paid);

using System.Text.Json.Serialization;

namespace Contracts;

public record PaymentRequested(
    [property: JsonRequired] Guid OrderId,
    [property: JsonRequired] Guid UserId,
    [property: JsonRequired] decimal Amount);

public record PaymentCompleted(
    [property: JsonRequired] Guid OrderId,
    [property: JsonRequired] bool Paid);

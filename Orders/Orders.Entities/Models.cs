namespace Orders.Entities;

public record Order(Guid Id, Guid UserId, decimal Amount, string Description, string Status);

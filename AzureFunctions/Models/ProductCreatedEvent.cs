namespace Azure_Functions.Models;

public sealed record ProductCreatedEvent(
    int ProductId,
    string ProductName,
    DateTimeOffset CreatedAt
);
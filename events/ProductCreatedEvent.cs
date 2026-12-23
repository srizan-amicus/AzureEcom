namespace EcommerceAPI.Events
{
    public sealed record ProductCreatedEvent(
        int ProductId,
        string ProductName,
        DateTimeOffset CreatedAt
    );
}
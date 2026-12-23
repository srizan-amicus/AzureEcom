namespace EcommerceAPI.Services.Interfaces
{
    public interface IEventPublisher
    {
        Task PublishAsync<T>(
            T eventData,
            string messageId,
            CancellationToken cancellationToken = default)
            where T : class;
    }
}
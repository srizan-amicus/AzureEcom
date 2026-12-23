using System.Text.Json;
using Azure.Messaging.ServiceBus;
using EcommerceAPI.Services.Interfaces;

namespace EcommerceAPI.Services.Implementations
{
    public sealed class EventPublisher : IEventPublisher, IAsyncDisposable
    {
        private readonly ServiceBusSender _sender;

        public EventPublisher(
            ServiceBusClient serviceBusClient,
            IConfiguration configuration)
        {
            var topicName =
                configuration["AzureServiceBus:TopicName"]
                ?? throw new InvalidOperationException(
                    "Service Bus topic name is missing.");

            _sender = serviceBusClient.CreateSender(topicName);
        }

        public async Task PublishAsync<T>(
            T eventData,
            string messageId,
            CancellationToken cancellationToken = default)
            where T : class
        {
            ArgumentNullException.ThrowIfNull(eventData);
            ArgumentException.ThrowIfNullOrWhiteSpace(messageId);

            var message = new ServiceBusMessage(
                JsonSerializer.Serialize(eventData))
            {
                MessageId = messageId,
                ContentType = "application/json",
                Subject = typeof(T).Name
            };

            await _sender.SendMessageAsync(
                message,
                cancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            await _sender.DisposeAsync();
        }
    }
}
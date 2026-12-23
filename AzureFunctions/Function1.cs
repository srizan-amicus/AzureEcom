
using System.Globalization;
using System.Text.Json;
using Azure.Data.Tables;
using Azure.Messaging.ServiceBus;
using Azure_Functions.Models;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace Azure_Functions;

public class ProductCreatedFunction
{
    private readonly ILogger<ProductCreatedFunction> _logger;

    public ProductCreatedFunction(
        ILogger<ProductCreatedFunction> logger)
    {
        _logger = logger;
    }

    [Function(nameof(ProductCreatedFunction))]
    [TableOutput("ProductAudit", Connection = "AzureWebJobsStorage")]
    public TableEntity Run(
        [ServiceBusTrigger(
            "product-events",
            "inventory-sync",
            Connection = "ServiceBusConnection")]
        ServiceBusReceivedMessage message)
    {
        _logger.LogInformation(
            "Received ProductCreated event. Message ID: {MessageId}",
            message.MessageId);

        var productCreatedEvent =
            JsonSerializer.Deserialize<ProductCreatedEvent>(
                message.Body.ToString(),
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

        if (productCreatedEvent is null)
        {
            throw new InvalidOperationException(
                "Message contains an empty or invalid event.");
        }

        if (productCreatedEvent.ProductId <= 0 ||
            string.IsNullOrWhiteSpace(productCreatedEvent.ProductName) ||
            productCreatedEvent.CreatedAt == default)
        {
            throw new InvalidOperationException(
                "ProductCreated event contains invalid product data.");
        }

        var partitionKey =
            productCreatedEvent.CreatedAt.UtcDateTime.ToString(
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture);

        var rowKey =
            productCreatedEvent.ProductId.ToString(
                CultureInfo.InvariantCulture);

        var auditRecord = new TableEntity(
            partitionKey,
            rowKey)
        {
            ["ProductName"] = productCreatedEvent.ProductName,
            ["CreatedAt"] = productCreatedEvent.CreatedAt.UtcDateTime,
            ["MessageId"] = message.MessageId,
            ["EventType"] = "ProductCreated"
        };

        _logger.LogInformation(
            "Created audit record for Product ID: {ProductId}",
            productCreatedEvent.ProductId);

        return auditRecord;
    }
}

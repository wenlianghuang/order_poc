using System.Diagnostics;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using OrderService.Infrastructure.Observability;

namespace OrderService.Infrastructure.Outbox;

public sealed class ShippingOutboxHandler : IOutboxHandler
{
    public const string HttpClientName = "shipments";
    private readonly IHttpClientFactory _httpClients;
    private readonly ILogger<ShippingOutboxHandler> _logger;

    public ShippingOutboxHandler(string type, IHttpClientFactory httpClients, ILogger<ShippingOutboxHandler> logger)
    {
        Type = type;
        _httpClients = httpClients;
        _logger = logger;
    }

    public string Type { get; }

    public async Task HandleAsync(OutboxNotification notification, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(notification.Payload, out var orderId))
            throw new InvalidOperationException($"Outbox payload is not an order id: {notification.Payload}");

        using var activity = OutboxTracing.Source.StartActivity($"outbox.{notification.Type}");
        activity?.SetTag("messaging.message_id", notification.MessageId.ToString("D"));
        activity?.SetTag("messaging.operation", "process");
        activity?.SetTag("order.id", orderId.ToString("D"));
        activity?.SetTag("outbox.type", notification.Type);

        using var _ = CorrelationId.Push(notification.MessageId.ToString("D"));
        activity?.SetTag("correlation.id", notification.MessageId.ToString("D"));
        using (_logger.BeginScope(new Dictionary<string, object>
        {
            [CorrelationId.LogScopeKey] = notification.MessageId.ToString("D"),
            ["OrderId"] = orderId,
            ["MessageId"] = notification.MessageId,
            ["MessageType"] = notification.Type
        }))
        {
            var client = _httpClients.CreateClient(HttpClientName);
            var response = await client.PostAsJsonAsync(
                "/shipments",
                new ShipmentDelivery(notification.MessageId, orderId, notification.Type),
                cancellationToken);
            response.EnsureSuccessStatusCode();

            _logger.LogInformation(
                "Processed outbox message {MessageId} {MessageType} {OrderId}",
                notification.MessageId,
                notification.Type,
                orderId);
        }
    }

    private sealed record ShipmentDelivery(Guid MessageId, Guid OrderId, string Type);
}

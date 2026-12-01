using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ShipmentService.Observability;
using ShipmentService.Persistence;

namespace ShipmentService.Api.Tests.Observability;

public sealed class MetricsEndpointTests : IClassFixture<ShipmentApiFactory>
{
    private readonly ShipmentApiFactory _factory;

    public MetricsEndpointTests(ShipmentApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Metrics_returns_counters_and_outbox_gauges()
    {
        var createdAt = DateTime.UtcNow.AddMinutes(-3);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ShipmentDbContext>();
            db.OutboxMessages.AddRange(
                new ShipmentOutboxMessage
                {
                    Id = Guid.NewGuid(),
                    Type = "FulfillmentPending",
                    Payload = Guid.NewGuid().ToString("D"),
                    CreatedAtUtc = createdAt,
                    AvailableAtUtc = createdAt,
                    AttemptCount = 0
                },
                new ShipmentOutboxMessage
                {
                    Id = Guid.NewGuid(),
                    Type = "FulfillmentPacked",
                    Payload = Guid.NewGuid().ToString("D"),
                    CreatedAtUtc = createdAt.AddMinutes(-1),
                    AvailableAtUtc = createdAt,
                    AttemptCount = 5,
                    LastError = "still failing",
                    DeadLetteredAtUtc = createdAt
                });
            await db.SaveChangesAsync();
        }

        _factory.Services.GetRequiredService<OutboxMetrics>().RecordProcessed(4);
        _factory.Services.GetRequiredService<OutboxMetrics>().RecordFailed(2);
        _factory.Services.GetRequiredService<OutboxMetrics>().RecordDeadLettered(1);

        var client = _factory.CreateClient();
        var response = await client.GetAsync("/metrics");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var outbox = document.RootElement.GetProperty("outbox");
        Assert.Equal(4, outbox.GetProperty("processedTotal").GetInt64());
        Assert.Equal(2, outbox.GetProperty("failedTotal").GetInt64());
        Assert.Equal(1, outbox.GetProperty("deadLetteredTotal").GetInt64());
        Assert.True(outbox.GetProperty("pendingCount").GetInt32() >= 1);
        Assert.True(outbox.GetProperty("deadLetterCount").GetInt32() >= 1);
        Assert.True(outbox.GetProperty("oldestPendingAgeSeconds").GetDouble() >= 120);
    }
}
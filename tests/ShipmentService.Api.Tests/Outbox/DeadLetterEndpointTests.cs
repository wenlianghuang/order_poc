using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ShipmentService.Persistence;
using ShipmentService.Security;

namespace ShipmentService.Api.Tests.Outbox;

public sealed class DeadLetterEndpointTests : IClassFixture<ShipmentApiFactory>
{
    private readonly ShipmentApiFactory _factory;

    public DeadLetterEndpointTests(ShipmentApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Dead_letters_require_api_key()
    {
        var client = _factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/outbox/dead-letters")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PostAsync($"/outbox/dead-letters/{Guid.NewGuid()}/replay", null)).StatusCode);
    }

    [Fact]
    public async Task Dead_letters_can_be_listed_and_replayed()
    {
        var deadLetterId = Guid.NewGuid();
        var createdAt = DateTime.UtcNow.AddMinutes(-10);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ShipmentDbContext>();
            db.OutboxMessages.AddRange(
                new ShipmentOutboxMessage
                {
                    Id = deadLetterId,
                    Type = "FulfillmentPacked",
                    Payload = Guid.NewGuid().ToString("D"),
                    CreatedAtUtc = createdAt,
                    AvailableAtUtc = createdAt,
                    AttemptCount = 5,
                    LastError = "order unavailable",
                    DeadLetteredAtUtc = createdAt.AddMinutes(5)
                },
                new ShipmentOutboxMessage
                {
                    Id = Guid.NewGuid(),
                    Type = "FulfillmentPending",
                    Payload = Guid.NewGuid().ToString("D"),
                    CreatedAtUtc = createdAt,
                    AvailableAtUtc = createdAt,
                    AttemptCount = 0
                });
            await db.SaveChangesAsync();
        }

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(ServiceApiKey.HeaderName, ShipmentApiFactory.ServiceApiKeyValue);

        var listResponse = await client.GetAsync("/outbox/dead-letters");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        using (var list = await JsonDocument.ParseAsync(await listResponse.Content.ReadAsStreamAsync()))
        {
            Assert.Contains(
                list.RootElement.EnumerateArray(),
                item => item.GetProperty("id").GetGuid() == deadLetterId
                    && item.GetProperty("type").GetString() == "FulfillmentPacked"
                    && item.GetProperty("lastError").GetString() == "order unavailable");
        }

        var replayResponse = await client.PostAsync($"/outbox/dead-letters/{deadLetterId}/replay", null);
        Assert.Equal(HttpStatusCode.OK, replayResponse.StatusCode);
        using (var replayed = await JsonDocument.ParseAsync(await replayResponse.Content.ReadAsStreamAsync()))
        {
            Assert.Equal(deadLetterId, replayed.RootElement.GetProperty("id").GetGuid());
            Assert.Equal(0, replayed.RootElement.GetProperty("attemptCount").GetInt32());
            Assert.Equal("order unavailable", replayed.RootElement.GetProperty("lastError").GetString());
        }

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ShipmentDbContext>();
            var message = await db.OutboxMessages.FindAsync(deadLetterId);
            Assert.NotNull(message);
            Assert.Null(message.DeadLetteredAtUtc);
            Assert.Equal(0, message.AttemptCount);
            Assert.Null(message.ProcessedAtUtc);
        }

        var missing = await client.PostAsync($"/outbox/dead-letters/{Guid.NewGuid()}/replay", null);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        var again = await client.PostAsync($"/outbox/dead-letters/{deadLetterId}/replay", null);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
    }
}
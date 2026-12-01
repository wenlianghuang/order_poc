using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderService.Application.Orders;
using OrderService.Infrastructure.Persistence;
using Services.Integration.Tests.Support;

namespace Services.Integration.Tests.Outbox;

public sealed class OrderShipmentPathTests : IClassFixture<LinkedServiceFixture>
{
    private readonly LinkedServiceFixture _fixture;

    public OrderShipmentPathTests(LinkedServiceFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Paying_an_order_creates_a_shipment_and_writes_fulfillment_pending_back()
    {
        var orders = await _fixture.CreateAuthenticatedClientAsync("path-pay", "password1");
        var shipments = _fixture.Shipments.CreateClient();

        var created = await orders.PostAsJsonAsync("/orders", new { customerName = "Ada", amount = 120m });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var orderId = await ReadIdAsync(created);

        Assert.Equal(HttpStatusCode.OK, (await orders.PostAsync($"/orders/{orderId}/pay", null)).StatusCode);
        await _fixture.DrainAsync();

        var shipmentList = await shipments.GetFromJsonAsync<JsonElement[]>("/shipments");
        Assert.NotNull(shipmentList);
        var shipment = Assert.Single(shipmentList, item => item.GetProperty("orderId").GetGuid() == orderId);
        Assert.Equal("Pending", shipment.GetProperty("status").GetString());

        var order = await orders.GetFromJsonAsync<JsonElement>($"/orders/{orderId}");
        Assert.Equal("Paid", order.GetProperty("status").GetString());
        Assert.Equal("Pending", order.GetProperty("fulfillment").GetString());
    }

    [Fact]
    public async Task Pack_and_ship_propagate_fulfillment_back_to_the_order()
    {
        var orders = await _fixture.CreateAuthenticatedClientAsync("path-ship", "password1");
        var shipments = _fixture.Shipments.CreateClient();

        var created = await orders.PostAsJsonAsync("/orders", new { customerName = "Grace", amount = 80m });
        var orderId = await ReadIdAsync(created);
        Assert.Equal(HttpStatusCode.OK, (await orders.PostAsync($"/orders/{orderId}/pay", null)).StatusCode);
        await _fixture.DrainAsync();

        var shipmentList = await shipments.GetFromJsonAsync<JsonElement[]>("/shipments");
        var shipmentId = Assert.Single(
            shipmentList!,
            item => item.GetProperty("orderId").GetGuid() == orderId).GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.OK, (await shipments.PostAsync($"/shipments/{shipmentId}/pack", null)).StatusCode);
        await _fixture.DrainAsync();
        var packed = await orders.GetFromJsonAsync<JsonElement>($"/orders/{orderId}");
        Assert.Equal("Packed", packed.GetProperty("fulfillment").GetString());

        Assert.Equal(HttpStatusCode.OK, (await shipments.PostAsync($"/shipments/{shipmentId}/ship", null)).StatusCode);
        await _fixture.DrainAsync();
        var shipped = await orders.GetFromJsonAsync<JsonElement>($"/orders/{orderId}");
        Assert.Equal("Paid", shipped.GetProperty("status").GetString());
        Assert.Equal("Shipped", shipped.GetProperty("fulfillment").GetString());
    }

    [Fact]
    public async Task Failed_outbox_delivery_retries_after_available_at_is_due()
    {
        var orders = await _fixture.CreateAuthenticatedClientAsync("path-retry", "password1");
        var created = await orders.PostAsJsonAsync("/orders", new { customerName = "Retry", amount = 50m });
        var orderId = await ReadIdAsync(created);
        await _fixture.DrainAsync();

        using (_fixture.BlockShipmentPeer())
        {
            Assert.Equal(HttpStatusCode.OK, (await orders.PostAsync($"/orders/{orderId}/pay", null)).StatusCode);
            var failed = await _fixture.OrderOutbox.ProcessPendingAsync();
            Assert.True(failed.Deferred >= 1);
        }

        await using (var scope = _fixture.Orders.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var pending = await db.OutboxMessages
                .Where(message =>
                    message.ProcessedAtUtc == null
                    && message.DeadLetteredAtUtc == null
                    && message.Type == OutboxMessageTypes.OrderPaid
                    && message.Payload == orderId.ToString())
                .ToListAsync();
            Assert.NotEmpty(pending);
            foreach (var message in pending)
                message.AvailableAtUtc = DateTime.UtcNow.AddSeconds(-1);
            await db.SaveChangesAsync();
        }

        await _fixture.DrainAsync();

        var shipments = _fixture.Shipments.CreateClient();
        var shipmentList = await shipments.GetFromJsonAsync<JsonElement[]>("/shipments");
        Assert.Contains(shipmentList!, item => item.GetProperty("orderId").GetGuid() == orderId);

        var order = await orders.GetFromJsonAsync<JsonElement>($"/orders/{orderId}");
        Assert.Equal("Pending", order.GetProperty("fulfillment").GetString());
    }

    private static async Task<Guid> ReadIdAsync(HttpResponseMessage response)
    {
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var document = await JsonDocument.ParseAsync(stream);
        return document.RootElement.GetProperty("id").GetGuid();
    }
}

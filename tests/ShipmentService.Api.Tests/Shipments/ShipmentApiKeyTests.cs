using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ShipmentService.Security;
using ShipmentService.Shipments;

namespace ShipmentService.Api.Tests.Shipments;

public sealed class ShipmentApiKeyTests : IClassFixture<ShipmentApiFactory>
{
    private readonly ShipmentApiFactory _factory;

    public ShipmentApiKeyTests(ShipmentApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Post_shipments_rejects_missing_or_wrong_api_key()
    {
        var client = _factory.CreateClient();
        var body = new
        {
            messageId = Guid.NewGuid(),
            orderId = Guid.NewGuid(),
            type = DeliveryTypes.OrderPaid
        };

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/shipments", body)).StatusCode);

        client.DefaultRequestHeaders.Add(ServiceApiKey.HeaderName, "wrong-key");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/shipments", body)).StatusCode);
    }

    [Fact]
    public async Task Post_shipments_with_api_key_creates_a_shipment_for_order_paid()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(ServiceApiKey.HeaderName, ShipmentApiFactory.ServiceApiKeyValue);

        var orderId = Guid.NewGuid();
        var response = await client.PostAsJsonAsync("/shipments", new
        {
            messageId = Guid.NewGuid(),
            orderId,
            type = DeliveryTypes.OrderPaid
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var body = await JsonDocument.ParseAsync(stream);
        Assert.Equal(orderId, body.RootElement.GetProperty("orderId").GetGuid());
        Assert.Equal(nameof(ShipmentStatus.Pending), body.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Get_shipments_stays_open_without_an_api_key()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/shipments");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}

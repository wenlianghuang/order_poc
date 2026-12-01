using System.Net;
using System.Net.Http.Json;
using ShipmentService.Api.Tests.Support;
using ShipmentService.Security;
using ShipmentService.Shipments;

namespace ShipmentService.Api.Tests.Shipments;

public sealed class ShipmentHttpContractTests : IClassFixture<ShipmentApiFactory>
{
    private readonly ShipmentApiFactory _factory;

    public ShipmentHttpContractTests(ShipmentApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Post_shipments_returns_400_with_field_errors_for_incomplete_input()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(ServiceApiKey.HeaderName, ShipmentApiFactory.ServiceApiKeyValue);

        var response = await client.PostAsJsonAsync("/shipments", new
        {
            messageId = (Guid?)null,
            orderId = (Guid?)null,
            type = (string?)null
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await HttpProblemAssertions.ReadJsonAsync(response);
        Assert.Equal("Message id is required.", Assert.Single(body.GetProperty("errors").GetProperty("messageId").EnumerateArray()).GetString());
        Assert.Equal("Order id is required.", Assert.Single(body.GetProperty("errors").GetProperty("orderId").EnumerateArray()).GetString());
        Assert.Equal("Type is required.", Assert.Single(body.GetProperty("errors").GetProperty("type").EnumerateArray()).GetString());
    }

    [Fact]
    public async Task Post_shipments_returns_204_for_order_created_and_200_when_paid_again()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(ServiceApiKey.HeaderName, ShipmentApiFactory.ServiceApiKeyValue);
        var orderId = Guid.NewGuid();

        var createdNotice = await client.PostAsJsonAsync("/shipments", new
        {
            messageId = Guid.NewGuid(),
            orderId,
            type = DeliveryTypes.OrderCreated
        });
        Assert.Equal(HttpStatusCode.NoContent, createdNotice.StatusCode);

        var paid = await client.PostAsJsonAsync("/shipments", new
        {
            messageId = Guid.NewGuid(),
            orderId,
            type = DeliveryTypes.OrderPaid
        });
        Assert.Equal(HttpStatusCode.Created, paid.StatusCode);

        var paidAgain = await client.PostAsJsonAsync("/shipments", new
        {
            messageId = Guid.NewGuid(),
            orderId,
            type = DeliveryTypes.OrderPaid
        });
        Assert.Equal(HttpStatusCode.OK, paidAgain.StatusCode);
    }

    [Fact]
    public async Task Pack_returns_422_when_called_twice()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(ServiceApiKey.HeaderName, ShipmentApiFactory.ServiceApiKeyValue);

        var created = await client.PostAsJsonAsync("/shipments", new
        {
            messageId = Guid.NewGuid(),
            orderId = Guid.NewGuid(),
            type = DeliveryTypes.OrderPaid
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var shipmentId = (await HttpProblemAssertions.ReadJsonAsync(created)).GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/shipments/{shipmentId}/pack", null)).StatusCode);

        var response = await client.PostAsync($"/shipments/{shipmentId}/pack", null);
        await HttpProblemAssertions.AssertProblemAsync(
            response,
            HttpStatusCode.UnprocessableEntity,
            "Business rule violated",
            "Shipment is already packed.");
    }
}

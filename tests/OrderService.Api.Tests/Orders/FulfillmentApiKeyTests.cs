using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using OrderService.Api.Tests.Auth;
using OrderService.Infrastructure.Security;

namespace OrderService.Api.Tests.Orders;

public sealed class FulfillmentApiKeyTests : IClassFixture<OrderApiFactory>
{
    private readonly OrderApiFactory _factory;

    public FulfillmentApiKeyTests(OrderApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Fulfillment_rejects_missing_or_wrong_api_key()
    {
        var client = _factory.CreateClient();
        var orderId = Guid.NewGuid();
        var body = new { fulfillment = "Pending" };

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync($"/orders/{orderId}/fulfillment", body)).StatusCode);

        client.DefaultRequestHeaders.Add(ServiceApiKey.HeaderName, "wrong-key");
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync($"/orders/{orderId}/fulfillment", body)).StatusCode);
    }

    [Fact]
    public async Task Fulfillment_rejects_bearer_token_without_api_key()
    {
        var owner = await _factory.CreateAuthenticatedClientAsync("fulfillment-jwt", "password1");

        var response = await owner.PostAsJsonAsync(
            $"/orders/{Guid.NewGuid()}/fulfillment",
            new { fulfillment = "Pending" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Fulfillment_with_api_key_updates_a_paid_order()
    {
        var owner = await _factory.CreateAuthenticatedClientAsync("fulfillment-owner", "password1");
        var created = await owner.PostAsJsonAsync("/orders", new { customerName = "Ada", amount = 120 });
        var orderId = await ReadIdAsync(created);
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsync($"/orders/{orderId}/pay", null)).StatusCode);

        var service = _factory.CreateClient();
        service.DefaultRequestHeaders.Add(ServiceApiKey.HeaderName, OrderApiFactory.ServiceApiKeyValue);

        var response = await service.PostAsJsonAsync(
            $"/orders/{orderId}/fulfillment",
            new { fulfillment = "Packed" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var body = await JsonDocument.ParseAsync(stream);
        Assert.Equal("Paid", body.RootElement.GetProperty("status").GetString());
        Assert.Equal("Packed", body.RootElement.GetProperty("fulfillment").GetString());
    }

    private static async Task<Guid> ReadIdAsync(HttpResponseMessage response)
    {
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var document = await JsonDocument.ParseAsync(stream);
        return document.RootElement.GetProperty("id").GetGuid();
    }
}

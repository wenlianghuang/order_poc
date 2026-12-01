using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using OrderService.Api.Tests.Auth;

namespace OrderService.Api.Tests.Orders;

public sealed class OrderAuthIsolationTests : IClassFixture<OrderApiFactory>
{
    private readonly OrderApiFactory _factory;

    public OrderAuthIsolationTests(OrderApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Order_routes_reject_requests_without_a_bearer_token()
    {
        var client = _factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/orders")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/orders", new { customerName = "Ada", amount = 120 })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/orders/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PutAsJsonAsync($"/orders/{Guid.NewGuid()}", new { customerName = "Ada", amount = 10 })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.DeleteAsync($"/orders/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync($"/orders/{Guid.NewGuid()}/pay", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync($"/orders/{Guid.NewGuid()}/cancel", null)).StatusCode);
    }

    [Fact]
    public async Task Owner_can_read_own_order_and_other_owner_sees_not_found()
    {
        var owner = await _factory.CreateAuthenticatedClientAsync("owner", "password1");
        var other = await _factory.CreateAuthenticatedClientAsync("other", "password1");

        var created = await owner.PostAsJsonAsync("/orders", new { customerName = "Ada", amount = 120 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var orderId = await ReadIdAsync(created);

        var own = await owner.GetAsync($"/orders/{orderId}");
        var hidden = await other.GetAsync($"/orders/{orderId}");

        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);

        var list = await other.GetFromJsonAsync<JsonElement[]>("/orders");
        Assert.NotNull(list);
        Assert.Empty(list);
    }

    [Fact]
    public async Task Other_owner_cannot_update_delete_pay_or_cancel()
    {
        var owner = await _factory.CreateAuthenticatedClientAsync("owner-mutate", "password1");
        var other = await _factory.CreateAuthenticatedClientAsync("other-mutate", "password1");

        var created = await owner.PostAsJsonAsync("/orders", new { customerName = "Ada", amount = 120 });
        var orderId = await ReadIdAsync(created);

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await other.PutAsJsonAsync($"/orders/{orderId}", new { customerName = "Grace", amount = 80 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/orders/{orderId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/orders/{orderId}/pay", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/orders/{orderId}/cancel", null)).StatusCode);

        var own = await owner.GetAsync($"/orders/{orderId}");
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        await using var stream = await own.Content.ReadAsStreamAsync();
        using var body = await JsonDocument.ParseAsync(stream);
        Assert.Equal("Ada", body.RootElement.GetProperty("customerName").GetString());
        Assert.Equal(120, body.RootElement.GetProperty("amount").GetDecimal());
        Assert.Equal("Draft", body.RootElement.GetProperty("status").GetString());
    }

    private static async Task<Guid> ReadIdAsync(HttpResponseMessage response)
    {
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var document = await JsonDocument.ParseAsync(stream);
        return document.RootElement.GetProperty("id").GetGuid();
    }
}

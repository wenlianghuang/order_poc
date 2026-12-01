using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using OrderService.Api.Tests.Auth;
using OrderService.Api.Tests.Support;

namespace OrderService.Api.Tests.Contracts;

public sealed class OrderHttpContractTests : IClassFixture<OrderApiFactory>
{
    private readonly OrderApiFactory _factory;

    public OrderHttpContractTests(OrderApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Create_returns_400_with_field_errors_for_incomplete_input()
    {
        var client = await _factory.CreateAuthenticatedClientAsync("contract-create", "password1");

        var response = await client.PostAsJsonAsync("/orders", new { customerName = "  ", amount = (decimal?)null });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await HttpProblemAssertions.ReadJsonAsync(response);
        Assert.Equal("Customer name is required.", Assert.Single(body.GetProperty("errors").GetProperty("customerName").EnumerateArray()).GetString());
        Assert.Equal("Amount is required.", Assert.Single(body.GetProperty("errors").GetProperty("amount").EnumerateArray()).GetString());
    }

    [Fact]
    public async Task Create_returns_400_when_amount_is_not_a_number()
    {
        var client = await _factory.CreateAuthenticatedClientAsync("contract-amount", "password1");

        using var content = new StringContent(
            """{"customerName":"Ada","amount":"abc"}""",
            Encoding.UTF8,
            "application/json");
        var response = await client.PostAsync("/orders", content);

        await HttpProblemAssertions.AssertValidationErrorAsync(
            response,
            "amount",
            "Amount must be a number.");
    }

    [Fact]
    public async Task Create_returns_422_when_amount_is_not_positive()
    {
        var client = await _factory.CreateAuthenticatedClientAsync("contract-zero", "password1");

        var response = await client.PostAsJsonAsync("/orders", new { customerName = "Ada", amount = 0 });

        await HttpProblemAssertions.AssertProblemAsync(
            response,
            HttpStatusCode.UnprocessableEntity,
            "Business rule violated",
            "Amount must be greater than zero.");
    }

    [Fact]
    public async Task Pay_returns_422_when_the_order_is_already_paid()
    {
        var client = await _factory.CreateAuthenticatedClientAsync("contract-pay", "password1");
        var created = await client.PostAsJsonAsync("/orders", new { customerName = "Ada", amount = 120 });
        var orderId = await ReadIdAsync(created);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/orders/{orderId}/pay", null)).StatusCode);

        var response = await client.PostAsync($"/orders/{orderId}/pay", null);

        await HttpProblemAssertions.AssertProblemAsync(
            response,
            HttpStatusCode.UnprocessableEntity,
            "Business rule violated",
            "Order is already paid.");
    }

    [Fact]
    public async Task Delete_returns_204_then_404_for_the_same_id()
    {
        var client = await _factory.CreateAuthenticatedClientAsync("contract-delete", "password1");
        var created = await client.PostAsJsonAsync("/orders", new { customerName = "Ada", amount = 120 });
        var orderId = await ReadIdAsync(created);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/orders/{orderId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/orders/{orderId}")).StatusCode);
    }

    private static async Task<Guid> ReadIdAsync(HttpResponseMessage response)
    {
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var document = await JsonDocument.ParseAsync(stream);
        return document.RootElement.GetProperty("id").GetGuid();
    }
}

using System.Net;

namespace ShipmentService.Api.Tests.Observability;

public sealed class HealthEndpointTests : IClassFixture<ShipmentApiFactory>
{
    private readonly ShipmentApiFactory _factory;

    public HealthEndpointTests(ShipmentApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Health_returns_200()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Ready_returns_200_when_the_database_is_reachable()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Ready", await response.Content.ReadAsStringAsync());
    }
}

using System.Net;
using ShipmentService.Observability;

namespace ShipmentService.Api.Tests.Observability;

public sealed class CorrelationIdTests : IClassFixture<ShipmentApiFactory>
{
    private readonly ShipmentApiFactory _factory;

    public CorrelationIdTests(ShipmentApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Response_echoes_incoming_correlation_id()
    {
        var client = _factory.CreateClient();
        var correlationId = Guid.NewGuid().ToString("D");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.TryAddWithoutValidation(CorrelationId.HeaderName, correlationId);

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(correlationId, Assert.Single(response.Headers.GetValues(CorrelationId.HeaderName)));
    }

    [Fact]
    public async Task Response_assigns_a_correlation_id_when_request_omits_it()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var correlationId = Assert.Single(response.Headers.GetValues(CorrelationId.HeaderName));
        Assert.True(Guid.TryParse(correlationId, out _));
    }
}

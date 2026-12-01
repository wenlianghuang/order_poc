using System.Net;
using ShipmentService.Observability;

namespace ShipmentService.Api.Tests.Observability;

public sealed class TracingEndpointTests : IClassFixture<ShipmentApiFactory>
{
    private readonly ShipmentApiFactory _factory;

    public TracingEndpointTests(ShipmentApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Response_includes_a_trace_id()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var traceId = Assert.Single(response.Headers.GetValues(OutboxTracing.TraceIdHeaderName));
        Assert.Equal(32, traceId.Length);
        Assert.True(traceId.All(char.IsAsciiHexDigit));
    }

    [Fact]
    public async Task Response_continues_an_incoming_traceparent()
    {
        var client = _factory.CreateClient();
        const string traceId = "4bf92f3577b34da6a3ce929d0e0e4736";
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.TryAddWithoutValidation(
            "traceparent",
            $"00-{traceId}-00f067aa0ba902b7-01");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(traceId, Assert.Single(response.Headers.GetValues(OutboxTracing.TraceIdHeaderName)));
    }
}

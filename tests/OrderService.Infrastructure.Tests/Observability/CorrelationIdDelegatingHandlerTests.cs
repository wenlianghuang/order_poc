using OrderService.Infrastructure.Observability;

namespace OrderService.Infrastructure.Tests.Observability;

public sealed class CorrelationIdDelegatingHandlerTests
{
    [Fact]
    public async Task SendAsync_adds_the_current_correlation_id_header()
    {
        var correlationId = Guid.NewGuid().ToString("D");
        var stub = new CaptureHandler();
        var handler = new CorrelationIdDelegatingHandler { InnerHandler = stub };
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5065") };

        using (CorrelationId.Push(correlationId))
        {
            using var response = await client.GetAsync("/shipments");
            Assert.Equal(System.Net.HttpStatusCode.NoContent, response.StatusCode);
        }

        Assert.NotNull(stub.Request);
        Assert.Equal(correlationId, Assert.Single(stub.Request.Headers.GetValues(CorrelationId.HeaderName)));
    }

    private sealed class CaptureHandler : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Request = request;
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.NoContent));
        }
    }
}

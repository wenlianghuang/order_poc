using OrderService.Infrastructure.Security;

namespace OrderService.Infrastructure.Tests.Security;

public sealed class ServiceApiKeyTests
{
    [Fact]
    public void Matches_accepts_the_same_key()
    {
        Assert.True(ServiceApiKey.Matches("order-shipment-dev-api-key", "order-shipment-dev-api-key"));
    }

    [Fact]
    public void Matches_rejects_a_wrong_or_missing_key()
    {
        Assert.False(ServiceApiKey.Matches("other-key", "order-shipment-dev-api-key"));
        Assert.False(ServiceApiKey.Matches(null, "order-shipment-dev-api-key"));
        Assert.False(ServiceApiKey.Matches("", "order-shipment-dev-api-key"));
        Assert.False(ServiceApiKey.Matches("order-shipment-dev-api-key", ""));
    }
}

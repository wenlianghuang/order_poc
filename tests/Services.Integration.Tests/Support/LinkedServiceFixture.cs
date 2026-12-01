extern alias ShipmentApi;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderService.Api.Auth;
using OrderService.Infrastructure.Outbox;
using OrderService.Infrastructure.Persistence;
using OrderService.Infrastructure.Security;
using FulfillmentOutboxProcessor = ShipmentApi::ShipmentService.Outbox.FulfillmentOutboxProcessor;
using OrderFulfillmentHandler = ShipmentApi::ShipmentService.Outbox.OrderFulfillmentHandler;
using ShipmentDbContext = ShipmentApi::ShipmentService.Persistence.ShipmentDbContext;
using ShipmentProgram = ShipmentApi::Program;
using ShipmentServiceApiKey = ShipmentApi::ShipmentService.Security.ServiceApiKey;
using ShipmentServiceAuthOptions = ShipmentApi::ShipmentService.Security.ServiceAuthOptions;

namespace Services.Integration.Tests.Support;

public sealed class LinkedServiceFixture : IDisposable
{
    public const string SharedApiKey = "integration-shared-api-key-16";

    private readonly SqliteConnection _orderConnection = new("DataSource=:memory:");
    private readonly SqliteConnection _shipmentConnection = new("DataSource=:memory:");
    private readonly PeerHandlerHolder _orderPeer = new();
    private readonly PeerHandlerHolder _shipmentPeer = new();

    public LinkedServiceFixture()
    {
        _orderConnection.Open();
        _shipmentConnection.Open();

        Orders = new LinkedOrderFactory(_orderConnection, _shipmentPeer);
        Shipments = new LinkedShipmentFactory(_shipmentConnection, _orderPeer);

        _ = Orders.CreateClient();
        _ = Shipments.CreateClient();

        _shipmentPeer.Handler = Shipments.Server.CreateHandler();
        _orderPeer.Handler = Orders.Server.CreateHandler();
    }

    public WebApplicationFactory<Program> Orders { get; }

    public WebApplicationFactory<ShipmentProgram> Shipments { get; }

    public OutboxProcessor OrderOutbox => Orders.Services.GetRequiredService<OutboxProcessor>();

    public FulfillmentOutboxProcessor ShipmentOutbox =>
        Shipments.Services.GetRequiredService<FulfillmentOutboxProcessor>();

    public async Task DrainAsync(int rounds = 5)
    {
        for (var i = 0; i < rounds; i++)
        {
            await OrderOutbox.ProcessPendingAsync();
            await ShipmentOutbox.ProcessPendingAsync();
        }
    }

    public IDisposable BlockShipmentPeer()
    {
        var previous = _shipmentPeer.Handler;
        _shipmentPeer.Handler = new FailingHandler();
        return new RestoreHandler(_shipmentPeer, previous);
    }

    public void Dispose()
    {
        Orders.Dispose();
        Shipments.Dispose();
        _orderConnection.Dispose();
        _shipmentConnection.Dispose();
        _shipmentPeer.Handler?.Dispose();
        _orderPeer.Handler?.Dispose();
    }

    private sealed class FailingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable));
    }

    private sealed class RestoreHandler(PeerHandlerHolder holder, HttpMessageHandler? previous) : IDisposable
    {
        public void Dispose() => holder.Handler = previous;
    }

    private sealed class LinkedOrderFactory(
        SqliteConnection connection,
        PeerHandlerHolder shipmentPeer) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=unused",
                    ["Shipments:BaseAddress"] = "http://shipment",
                    ["ServiceAuth:ApiKey"] = SharedApiKey,
                    ["Auth:Issuer"] = "OrderService.Integration",
                    ["Auth:Audience"] = "OrderService.Integration",
                    ["Auth:SigningKey"] = "order-service-integration-signing-key-32",
                    ["Auth:TokenLifetimeMinutes"] = "60"
                });
            });

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ServiceAuthOptions>();
                services.AddSingleton(new ServiceAuthOptions { ApiKey = SharedApiKey });

                services.RemoveAll<DbContextOptions<AppDbContext>>();
                services.RemoveAll<DbContextOptions>();
                services.RemoveAll(typeof(IDbContextOptionsConfiguration<AppDbContext>));
                services.AddSingleton(connection);
                services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));

                services.AddHttpClient(ShippingOutboxHandler.HttpClientName)
                    .ConfigureHttpClient(client =>
                    {
                        client.BaseAddress = new Uri("http://shipment");
                        client.DefaultRequestHeaders.Remove(ServiceApiKey.HeaderName);
                        client.DefaultRequestHeaders.Add(ServiceApiKey.HeaderName, SharedApiKey);
                    })
                    .ConfigurePrimaryHttpMessageHandler(() => new DeferredPeerHandler(shipmentPeer));
            });
        }
    }

    private sealed class LinkedShipmentFactory(
        SqliteConnection connection,
        PeerHandlerHolder orderPeer) : WebApplicationFactory<ShipmentProgram>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=unused",
                    ["Orders:BaseAddress"] = "http://orders",
                    ["ServiceAuth:ApiKey"] = SharedApiKey
                });
            });

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ShipmentServiceAuthOptions>();
                services.AddSingleton(new ShipmentServiceAuthOptions { ApiKey = SharedApiKey });

                services.RemoveAll<DbContextOptions<ShipmentDbContext>>();
                services.RemoveAll<DbContextOptions>();
                services.RemoveAll(typeof(IDbContextOptionsConfiguration<ShipmentDbContext>));
                services.AddSingleton(connection);
                services.AddDbContext<ShipmentDbContext>(options => options.UseSqlite(connection));

                services.AddHttpClient(OrderFulfillmentHandler.HttpClientName)
                    .ConfigureHttpClient(client =>
                    {
                        client.BaseAddress = new Uri("http://orders");
                        client.DefaultRequestHeaders.Remove(ShipmentServiceApiKey.HeaderName);
                        client.DefaultRequestHeaders.Add(ShipmentServiceApiKey.HeaderName, SharedApiKey);
                    })
                    .ConfigurePrimaryHttpMessageHandler(() => new DeferredPeerHandler(orderPeer));
            });
        }
    }
}

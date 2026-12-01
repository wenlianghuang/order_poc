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
using OrderService.Infrastructure.Persistence;

namespace OrderService.Api.Tests;

public sealed class OrderApiFactory : WebApplicationFactory<Program>
{
    public const string ServiceApiKeyValue = "order-api-tests-service-key";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public OrderApiFactory()
    {
        _connection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=unused",
                ["Shipments:BaseAddress"] = "http://127.0.0.1:9",
                ["ServiceAuth:ApiKey"] = ServiceApiKeyValue,
                ["Auth:Issuer"] = "OrderService.Tests",
                ["Auth:Audience"] = "OrderService.Tests",
                ["Auth:SigningKey"] = "order-service-api-tests-signing-key-32b",
                ["Auth:TokenLifetimeMinutes"] = "60"
            });
        });

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ServiceAuthOptions>();
            services.AddSingleton(new ServiceAuthOptions { ApiKey = ServiceApiKeyValue });

            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.RemoveAll(typeof(IDbContextOptionsConfiguration<AppDbContext>));

            services.AddSingleton(_connection);
            services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            _connection.Dispose();
    }
}

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ShipmentService.Persistence;
using ShipmentService.Security;

namespace ShipmentService.Api.Tests;

public sealed class ShipmentApiFactory : WebApplicationFactory<Program>
{
    public const string ServiceApiKeyValue = "shipment-api-tests-service-key";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public ShipmentApiFactory()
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
                ["Orders:BaseAddress"] = "http://127.0.0.1:9",
                ["ServiceAuth:ApiKey"] = ServiceApiKeyValue
            });
        });

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ServiceAuthOptions>();
            services.AddSingleton(new ServiceAuthOptions { ApiKey = ServiceApiKeyValue });

            services.RemoveAll<DbContextOptions<ShipmentDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.RemoveAll(typeof(IDbContextOptionsConfiguration<ShipmentDbContext>));

            services.AddSingleton(_connection);
            services.AddDbContext<ShipmentDbContext>(options => options.UseSqlite(_connection));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            _connection.Dispose();
    }
}

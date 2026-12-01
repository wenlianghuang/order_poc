using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using OrderService.Infrastructure.Observability;

namespace OrderService.Api.Observability;

public static class TracingExtensions
{
    public static IServiceCollection AddOrderServiceTracing(
        this IServiceCollection services,
        IHostEnvironment environment)
    {
        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService("OrderService"))
            .WithTracing(tracing =>
            {
                tracing
                    .AddSource(OutboxTracing.SourceName)
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation();

                if (!environment.IsEnvironment("Testing"))
                    tracing.AddConsoleExporter();
            });

        return services;
    }
}

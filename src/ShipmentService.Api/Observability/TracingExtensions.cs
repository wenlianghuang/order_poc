using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace ShipmentService.Observability;

public static class TracingExtensions
{
    public static IServiceCollection AddShipmentServiceTracing(
        this IServiceCollection services,
        IHostEnvironment environment)
    {
        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService("ShipmentService"))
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

using System.Diagnostics;
using OrderService.Infrastructure.Observability;
using OrderService.Infrastructure.Persistence;

namespace OrderService.Api.Observability;

public static class ObservabilityExtensions
{
    public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder app)
    {
        return app.Use(async (context, next) =>
        {
            var incoming = context.Request.Headers[CorrelationId.HeaderName].FirstOrDefault();
            var correlationId = string.IsNullOrWhiteSpace(incoming)
                ? Guid.NewGuid().ToString("D")
                : incoming.Trim();

            using var _ = CorrelationId.Push(correlationId);
            context.Response.OnStarting(() =>
            {
                context.Response.Headers[CorrelationId.HeaderName] = correlationId;
                return Task.CompletedTask;
            });

            var logger = context.RequestServices
                .GetRequiredService<ILoggerFactory>()
                .CreateLogger("OrderService.Http");

            using (logger.BeginScope(new Dictionary<string, object>
            {
                [CorrelationId.LogScopeKey] = correlationId
            }))
            {
                var started = Stopwatch.GetTimestamp();
                await next();
                logger.LogInformation(
                    "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {ElapsedMs} ms",
                    context.Request.Method,
                    context.Request.Path.Value,
                    context.Response.StatusCode,
                    Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            }
        });
    }

    public static IEndpointRouteBuilder MapObservabilityEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/health", () => Results.Text("Healthy", "text/plain"));
        endpoints.MapGet("/ready", async (AppDbContext db, CancellationToken cancellationToken) =>
        {
            var ready = await db.Database.CanConnectAsync(cancellationToken);
            return ready
                ? Results.Text("Ready", "text/plain")
                : Results.Text("NotReady", "text/plain", statusCode: StatusCodes.Status503ServiceUnavailable);
        });

        return endpoints;
    }
}

using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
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
            Activity.Current?.SetTag("correlation.id", correlationId);
            context.Response.OnStarting(() =>
            {
                context.Response.Headers[CorrelationId.HeaderName] = correlationId;
                if (Activity.Current is { } activity)
                    context.Response.Headers[OutboxTracing.TraceIdHeaderName] = activity.TraceId.ToString();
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
        endpoints.MapGet("/metrics", async (
            AppDbContext db,
            OutboxMetrics metrics,
            CancellationToken cancellationToken) =>
        {
            var snapshot = metrics.Snapshot();
            var now = DateTime.UtcNow;
            var pendingCreatedAt = await db.OutboxMessages
                .Where(message => message.ProcessedAtUtc == null && message.DeadLetteredAtUtc == null)
                .Select(message => (DateTime?)message.CreatedAtUtc)
                .ToListAsync(cancellationToken);
            var deadLetterCount = await db.OutboxMessages
                .CountAsync(message => message.DeadLetteredAtUtc != null, cancellationToken);
            var oldestCreatedAt = pendingCreatedAt.Count == 0
                ? (DateTime?)null
                : pendingCreatedAt.Min();

            return Results.Json(new
            {
                outbox = new
                {
                    processedTotal = snapshot.ProcessedTotal,
                    failedTotal = snapshot.FailedTotal,
                    deadLetteredTotal = snapshot.DeadLetteredTotal,
                    pendingCount = pendingCreatedAt.Count,
                    deadLetterCount,
                    oldestPendingAgeSeconds = oldestCreatedAt is null
                        ? (double?)null
                        : Math.Max(0, (now - oldestCreatedAt.Value).TotalSeconds)
                }
            });
        });

        return endpoints;
    }
}

using System.Diagnostics;

namespace OrderService.Infrastructure.Observability;

public static class OutboxTracing
{
    public const string SourceName = "OrderService.Outbox";
    public const string TraceIdHeaderName = "X-Trace-Id";

    public static readonly ActivitySource Source = new(SourceName);
}

using System.Diagnostics;

namespace ShipmentService.Observability;

public static class OutboxTracing
{
    public const string SourceName = "ShipmentService.Outbox";
    public const string TraceIdHeaderName = "X-Trace-Id";

    public static readonly ActivitySource Source = new(SourceName);
}

using OrderService.Infrastructure.Observability;

namespace OrderService.Infrastructure.Tests.Observability;

public sealed class OutboxMetricsTests
{
    [Fact]
    public void Snapshot_starts_at_zero_and_accumulates()
    {
        var metrics = new OutboxMetrics();

        metrics.RecordProcessed(2);
        metrics.RecordFailed(1);
        metrics.RecordDeadLettered(1);
        metrics.RecordProcessed(0);
        metrics.RecordFailed(-1);

        var snapshot = metrics.Snapshot();

        Assert.Equal(2, snapshot.ProcessedTotal);
        Assert.Equal(1, snapshot.FailedTotal);
        Assert.Equal(1, snapshot.DeadLetteredTotal);
    }
}

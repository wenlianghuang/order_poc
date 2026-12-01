namespace OrderService.Infrastructure.Observability;

public sealed class OutboxMetrics
{
    private long _processedTotal;
    private long _failedTotal;
    private long _deadLetteredTotal;

    public void RecordProcessed(int count)
    {
        if (count > 0)
            Interlocked.Add(ref _processedTotal, count);
    }

    public void RecordFailed(int count)
    {
        if (count > 0)
            Interlocked.Add(ref _failedTotal, count);
    }

    public void RecordDeadLettered(int count)
    {
        if (count > 0)
            Interlocked.Add(ref _deadLetteredTotal, count);
    }

    public OutboxMetricCounters Snapshot() => new(
        Interlocked.Read(ref _processedTotal),
        Interlocked.Read(ref _failedTotal),
        Interlocked.Read(ref _deadLetteredTotal));
}

public readonly record struct OutboxMetricCounters(
    long ProcessedTotal,
    long FailedTotal,
    long DeadLetteredTotal);

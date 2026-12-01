using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ShipmentService.Observability;
using ShipmentService.Persistence;

namespace ShipmentService.Outbox;

public sealed class FulfillmentOutboxProcessor
{
    private readonly IServiceScopeFactory _scopes;
    private readonly OutboxMetrics _metrics;
    private readonly ILogger<FulfillmentOutboxProcessor> _logger;

    public FulfillmentOutboxProcessor(
        IServiceScopeFactory scopes,
        OutboxMetrics metrics,
        ILogger<FulfillmentOutboxProcessor> logger)
    {
        _scopes = scopes;
        _metrics = metrics;
        _logger = logger;
    }

    public async Task<FulfillmentBatchResult> ProcessPendingAsync(CancellationToken cancellationToken = default)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ShipmentDbContext>();
        var dispatcher = scope.ServiceProvider.GetRequiredService<FulfillmentDispatcher>();
        var now = DateTime.UtcNow;
        var pending = await db.OutboxMessages
            .Where(message =>
                message.ProcessedAtUtc == null
                && message.DeadLetteredAtUtc == null
                && message.AvailableAtUtc <= now)
            .OrderBy(message => message.AvailableAtUtc)
            .ThenBy(message => message.CreatedAtUtc)
            .Take(20)
            .ToListAsync(cancellationToken);

        if (pending.Count == 0)
            return new FulfillmentBatchResult(0, 0);

        var notices = pending
            .Select(message => new FulfillmentNotice(message.Id, message.Type, message.Payload))
            .ToArray();
        var result = await dispatcher.DispatchAsync(notices, cancellationToken);
        var processedIds = result.ProcessedIds.ToHashSet();
        var processedAtUtc = DateTime.UtcNow;
        var deadLettered = 0;

        foreach (var message in pending)
        {
            if (processedIds.Contains(message.Id))
                message.ProcessedAtUtc = processedAtUtc;
        }

        foreach (var failure in result.Failures)
        {
            var message = pending.First(item => item.Id == failure.MessageId);
            OutboxRetry.RegisterFailure(message, failure.Error, processedAtUtc);
            if (message.DeadLetteredAtUtc is not null)
            {
                deadLettered++;
                _logger.LogError(
                    "Fulfillment notice dead-lettered {MessageId} {MessageType} after {AttemptCount} attempts: {Error}",
                    message.Id,
                    message.Type,
                    message.AttemptCount,
                    message.LastError);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        _metrics.RecordProcessed(processedIds.Count);
        _metrics.RecordFailed(result.Failures.Count);
        _metrics.RecordDeadLettered(deadLettered);
        return new FulfillmentBatchResult(processedIds.Count, result.Failures.Count);
    }
}

public readonly record struct FulfillmentBatchResult(int Processed, int Deferred);

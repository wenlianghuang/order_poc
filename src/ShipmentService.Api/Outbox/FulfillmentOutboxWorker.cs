using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ShipmentService.Persistence;

namespace ShipmentService.Outbox;

public sealed class FulfillmentOutboxWorker : BackgroundService
{
    private static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(2);
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<FulfillmentOutboxWorker> _logger;

    public FulfillmentOutboxWorker(IServiceScopeFactory scopes, ILogger<FulfillmentOutboxWorker> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Fulfillment outbox worker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var batch = await ProcessPendingAsync(stoppingToken);
                if (batch.Processed == 0 || batch.Deferred > 0)
                    await Task.Delay(IdleDelay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Fulfillment outbox processing failed.");
                try
                {
                    await Task.Delay(IdleDelay, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }

    private async Task<FulfillmentBatch> ProcessPendingAsync(CancellationToken stoppingToken)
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
            .ToListAsync(stoppingToken);

        if (pending.Count == 0)
            return new FulfillmentBatch(0, 0);

        var notices = pending
            .Select(message => new FulfillmentNotice(message.Id, message.Type, message.Payload))
            .ToArray();
        var result = await dispatcher.DispatchAsync(notices, stoppingToken);
        var processedIds = result.ProcessedIds.ToHashSet();
        var processedAtUtc = DateTime.UtcNow;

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
                _logger.LogError(
                    "Fulfillment notice dead-lettered {MessageId} {MessageType} after {AttemptCount} attempts: {Error}",
                    message.Id,
                    message.Type,
                    message.AttemptCount,
                    message.LastError);
            }
        }

        await db.SaveChangesAsync(stoppingToken);
        return new FulfillmentBatch(processedIds.Count, result.Failures.Count);
    }

    private readonly record struct FulfillmentBatch(int Processed, int Deferred);
}

using Microsoft.Extensions.Logging;

namespace ShipmentService.Outbox;

public sealed class FulfillmentDispatcher
{
    private readonly Dictionary<string, IFulfillmentHandler> _handlers;
    private readonly ILogger<FulfillmentDispatcher> _logger;

    public FulfillmentDispatcher(IEnumerable<IFulfillmentHandler> handlers, ILogger<FulfillmentDispatcher> logger)
    {
        _logger = logger;
        _handlers = new Dictionary<string, IFulfillmentHandler>(StringComparer.Ordinal);
        foreach (var handler in handlers)
        {
            if (!_handlers.TryAdd(handler.Type, handler))
                throw new InvalidOperationException($"Duplicate fulfillment handler for {handler.Type}.");
        }
    }

    public async Task<FulfillmentDispatchResult> DispatchAsync(
        IReadOnlyList<FulfillmentNotice> pending,
        CancellationToken cancellationToken)
    {
        var processed = new List<Guid>();
        var failures = new List<FulfillmentDispatchFailure>();
        foreach (var notice in pending)
        {
            var failure = await TryDispatchAsync(notice, cancellationToken);
            if (failure is null)
                processed.Add(notice.MessageId);
            else
                failures.Add(failure);
        }

        return new FulfillmentDispatchResult(processed, failures);
    }

    private async Task<FulfillmentDispatchFailure?> TryDispatchAsync(
        FulfillmentNotice notice,
        CancellationToken cancellationToken)
    {
        if (!_handlers.TryGetValue(notice.Type, out var handler))
        {
            var error = $"No handler for fulfillment notice type {notice.Type}.";
            _logger.LogError(
                "No handler for fulfillment notice {MessageId} {MessageType}",
                notice.MessageId,
                notice.Type);
            return new FulfillmentDispatchFailure(notice.MessageId, error);
        }

        try
        {
            await handler.HandleAsync(notice, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Fulfillment handler failed for {MessageId} {MessageType}",
                notice.MessageId,
                notice.Type);
            return new FulfillmentDispatchFailure(notice.MessageId, exception.Message);
        }

        return null;
    }
}

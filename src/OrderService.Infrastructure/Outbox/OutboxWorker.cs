using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace OrderService.Infrastructure.Outbox;

public sealed class OutboxWorker : BackgroundService
{
    private static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(2);
    private readonly OutboxProcessor _processor;
    private readonly ILogger<OutboxWorker> _logger;

    public OutboxWorker(OutboxProcessor processor, ILogger<OutboxWorker> logger)
    {
        _processor = processor;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Outbox worker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var batch = await _processor.ProcessPendingAsync(stoppingToken);
                if (batch.Processed == 0 || batch.Deferred > 0)
                    await Task.Delay(IdleDelay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Outbox processing failed.");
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
}

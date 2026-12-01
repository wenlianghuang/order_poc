using OrderService.Infrastructure.Persistence;

namespace OrderService.Infrastructure.Outbox;

public static class OutboxRetry
{
    public const int MaxAttempts = 5;
    public const int LastErrorMaxLength = 1000;
    public static readonly TimeSpan BaseDelay = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan MaxDelay = TimeSpan.FromMinutes(1);

    public static DateTime NextAvailableAtUtc(int attemptCount, DateTime utcNow)
    {
        if (attemptCount < 1)
            throw new ArgumentOutOfRangeException(nameof(attemptCount), "Attempt count must be at least 1.");

        var shift = Math.Min(attemptCount - 1, 16);
        var delayTicks = BaseDelay.Ticks * (1L << shift);
        var delay = delayTicks >= MaxDelay.Ticks
            ? MaxDelay
            : TimeSpan.FromTicks(delayTicks);
        return utcNow.Add(delay);
    }

    public static void RegisterFailure(OutboxMessage message, string error, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(message);

        message.AttemptCount += 1;
        message.LastError = TruncateError(error);

        if (message.AttemptCount >= MaxAttempts)
        {
            message.DeadLetteredAtUtc = utcNow;
            return;
        }

        message.AvailableAtUtc = NextAvailableAtUtc(message.AttemptCount, utcNow);
    }

    public static bool TryPrepareReplay(OutboxMessage message, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (message.ProcessedAtUtc is not null || message.DeadLetteredAtUtc is null)
            return false;

        message.AttemptCount = 0;
        message.DeadLetteredAtUtc = null;
        message.AvailableAtUtc = utcNow;
        return true;
    }

    public static string TruncateError(string? error)
    {
        if (string.IsNullOrWhiteSpace(error))
            return "Unknown error.";

        var trimmed = error.Trim();
        return trimmed.Length <= LastErrorMaxLength
            ? trimmed
            : trimmed[..LastErrorMaxLength];
    }
}

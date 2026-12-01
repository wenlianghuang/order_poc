using OrderService.Infrastructure.Outbox;
using OrderService.Infrastructure.Persistence;

namespace OrderService.Infrastructure.Tests.Outbox;

public sealed class OutboxRetryTests
{
    [Fact]
    public void NextAvailableAtUtc_doubles_until_the_cap()
    {
        var now = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

        Assert.Equal(now.AddSeconds(2), OutboxRetry.NextAvailableAtUtc(1, now));
        Assert.Equal(now.AddSeconds(4), OutboxRetry.NextAvailableAtUtc(2, now));
        Assert.Equal(now.AddSeconds(8), OutboxRetry.NextAvailableAtUtc(3, now));
        Assert.Equal(now.AddMinutes(1), OutboxRetry.NextAvailableAtUtc(6, now));
    }

    [Fact]
    public void RegisterFailure_schedules_backoff_before_the_limit()
    {
        var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var message = Message(now);

        OutboxRetry.RegisterFailure(message, "shipment unavailable", now);

        Assert.Equal(1, message.AttemptCount);
        Assert.Equal("shipment unavailable", message.LastError);
        Assert.Equal(now.AddSeconds(2), message.AvailableAtUtc);
        Assert.Null(message.DeadLetteredAtUtc);
    }

    [Fact]
    public void RegisterFailure_dead_letters_after_max_attempts()
    {
        var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var message = Message(now);
        message.AttemptCount = OutboxRetry.MaxAttempts - 1;

        OutboxRetry.RegisterFailure(message, "still failing", now);

        Assert.Equal(OutboxRetry.MaxAttempts, message.AttemptCount);
        Assert.Equal("still failing", message.LastError);
        Assert.Equal(now, message.DeadLetteredAtUtc);
    }

    [Fact]
    public void TruncateError_limits_length()
    {
        var error = new string('x', OutboxRetry.LastErrorMaxLength + 25);

        var truncated = OutboxRetry.TruncateError(error);

        Assert.Equal(OutboxRetry.LastErrorMaxLength, truncated.Length);
    }

    [Fact]
    public void TryPrepareReplay_resets_a_dead_lettered_message()
    {
        var createdAt = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var now = createdAt.AddMinutes(10);
        var message = Message(createdAt);
        message.AttemptCount = OutboxRetry.MaxAttempts;
        message.LastError = "shipment unavailable";
        message.DeadLetteredAtUtc = createdAt.AddMinutes(5);

        Assert.True(OutboxRetry.TryPrepareReplay(message, now));

        Assert.Equal(0, message.AttemptCount);
        Assert.Null(message.DeadLetteredAtUtc);
        Assert.Equal(now, message.AvailableAtUtc);
        Assert.Equal("shipment unavailable", message.LastError);
    }

    [Fact]
    public void TryPrepareReplay_rejects_messages_that_are_not_dead_lettered()
    {
        var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var pending = Message(now);
        var processed = Message(now);
        processed.ProcessedAtUtc = now;

        Assert.False(OutboxRetry.TryPrepareReplay(pending, now));
        Assert.False(OutboxRetry.TryPrepareReplay(processed, now));
    }

    private static OutboxMessage Message(DateTime createdAtUtc) => new()
    {
        Id = Guid.NewGuid(),
        Type = "OrderPaid",
        Payload = Guid.NewGuid().ToString("D"),
        CreatedAtUtc = createdAtUtc,
        AvailableAtUtc = createdAtUtc,
        AttemptCount = 0
    };
}

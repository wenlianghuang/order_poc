namespace OrderService.Infrastructure.Outbox;

public sealed record OutboxDispatchResult(
    IReadOnlyList<Guid> ProcessedIds,
    IReadOnlyList<OutboxDispatchFailure> Failures);

public sealed record OutboxDispatchFailure(Guid MessageId, string Error);

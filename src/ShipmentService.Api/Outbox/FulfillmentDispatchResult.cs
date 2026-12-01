namespace ShipmentService.Outbox;

public sealed record FulfillmentDispatchResult(
    IReadOnlyList<Guid> ProcessedIds,
    IReadOnlyList<FulfillmentDispatchFailure> Failures);

public sealed record FulfillmentDispatchFailure(Guid MessageId, string Error);

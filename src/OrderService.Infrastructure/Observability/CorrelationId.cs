namespace OrderService.Infrastructure.Observability;

public static class CorrelationId
{
    public const string HeaderName = "X-Correlation-Id";
    public const string LogScopeKey = "CorrelationId";

    private static readonly AsyncLocal<string?> CurrentValue = new();

    public static string? Current => CurrentValue.Value;

    public static IDisposable Push(string correlationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(correlationId);
        var previous = CurrentValue.Value;
        CurrentValue.Value = correlationId.Trim();
        return new Restorer(previous);
    }

    private sealed class Restorer(string? previous) : IDisposable
    {
        public void Dispose() => CurrentValue.Value = previous;
    }
}

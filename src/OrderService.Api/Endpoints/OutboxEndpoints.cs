using Microsoft.EntityFrameworkCore;
using OrderService.Api.Auth;
using OrderService.Infrastructure.Outbox;
using OrderService.Infrastructure.Persistence;

namespace OrderService.Api.Endpoints;

public static class OutboxEndpoints
{
    private const int DeadLetterListLimit = 50;

    public static IEndpointRouteBuilder MapOutboxEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/outbox");

        group.MapGet("/dead-letters", async (AppDbContext db, CancellationToken cancellationToken) =>
        {
            var items = await db.OutboxMessages
                .AsNoTracking()
                .Where(message => message.DeadLetteredAtUtc != null && message.ProcessedAtUtc == null)
                .OrderByDescending(message => message.DeadLetteredAtUtc)
                .ThenByDescending(message => message.CreatedAtUtc)
                .Take(DeadLetterListLimit)
                .Select(message => new DeadLetterDto(
                    message.Id,
                    message.Type,
                    message.Payload,
                    message.AttemptCount,
                    message.LastError,
                    message.CreatedAtUtc,
                    message.DeadLetteredAtUtc!.Value))
                .ToListAsync(cancellationToken);

            return Results.Ok(items);
        }).RequireServiceApiKey();

        group.MapPost("/dead-letters/{id:guid}/replay", async (
            Guid id,
            AppDbContext db,
            CancellationToken cancellationToken) =>
        {
            var message = await db.OutboxMessages
                .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
            if (message is null || !OutboxRetry.TryPrepareReplay(message, DateTime.UtcNow))
                return Results.NotFound();

            await db.SaveChangesAsync(cancellationToken);
            return Results.Ok(new ReplayedOutboxDto(
                message.Id,
                message.Type,
                message.Payload,
                message.AttemptCount,
                message.LastError,
                message.CreatedAtUtc,
                message.AvailableAtUtc));
        }).RequireServiceApiKey();

        return app;
    }

    private sealed record DeadLetterDto(
        Guid Id,
        string Type,
        string Payload,
        int AttemptCount,
        string? LastError,
        DateTime CreatedAtUtc,
        DateTime DeadLetteredAtUtc);

    private sealed record ReplayedOutboxDto(
        Guid Id,
        string Type,
        string Payload,
        int AttemptCount,
        string? LastError,
        DateTime CreatedAtUtc,
        DateTime AvailableAtUtc);
}

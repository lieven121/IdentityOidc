using Identity.App.Data;
using Identity.App.Services;
using Microsoft.EntityFrameworkCore;

namespace Identity.App.Workers;

/// <summary>
/// Writes the queued audit events (<see cref="AuditLogQueue"/>) to the AuditLogEntries table in
/// batches, filling in the user's email. Flushes what is left on shutdown.
/// </summary>
[RegisterHostedService]
public class AuditLogWriter(
    AuditLogQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<AuditLogWriter> logger) : BackgroundService
{
    private const int MaxBatchSize = 200;

    // Wait a moment after the first event so a burst ends up in one insert.
    private static readonly TimeSpan BatchDelay = TimeSpan.FromMilliseconds(250);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (await queue.Reader.WaitToReadAsync(stoppingToken))
            {
                await Task.Delay(BatchDelay, stoppingToken);
                await WriteAvailableAsync();
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }

        await WriteAvailableAsync();
    }

    private async Task WriteAvailableAsync()
    {
        var batch = new List<AuditLogEntry>(MaxBatchSize);
        while (true)
        {
            batch.Clear();
            while (batch.Count < MaxBatchSize && queue.Reader.TryRead(out var entry))
                batch.Add(entry);
            if (batch.Count == 0)
                break;
            await WriteAsync(batch);
        }

        var dropped = queue.TakeDroppedCount();
        if (dropped > 0)
            logger.LogWarning("{Count} audit events were dropped because the audit queue was full.", dropped);
    }

    private async Task WriteAsync(List<AuditLogEntry> batch)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var userIds = batch
                .Where(e => e.UserId != null && e.UserEmail == null)
                .Select(e => e.UserId!)
                .Distinct()
                .ToList();
            if (userIds.Count > 0)
            {
                var emails = await db.Users
                    .Where(u => userIds.Contains(u.Id))
                    .Select(u => new { u.Id, u.Email })
                    .ToDictionaryAsync(u => u.Id, u => u.Email);
                foreach (var entry in batch.Where(e => e.UserId != null && e.UserEmail == null))
                    entry.UserEmail = emails.GetValueOrDefault(entry.UserId!);
            }

            db.AuditLogEntries.AddRange(batch);
            await db.SaveChangesAsync();
        }
        catch (Exception exception)
        {
            // The events are still in the ILogger output (SecurityAudit logs them too).
            logger.LogError(exception, "Failed to write {Count} audit events to the database.", batch.Count);
        }
    }
}

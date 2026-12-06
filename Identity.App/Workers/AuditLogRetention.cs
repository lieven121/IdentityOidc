using Identity.App.Data;
using Identity.App.Services;
using Identity.App.Services.Settings;
using Microsoft.EntityFrameworkCore;

namespace Identity.App.Workers;

/// <summary>
/// Deletes audit log entries older than <see cref="LogSettings.RetentionDays"/>: once after
/// start-up, then daily, and right away when the log settings are saved.
/// </summary>
[RegisterHostedService]
public class AuditLogRetention(
    IServiceScopeFactory scopeFactory,
    SettingsService settings,
    IHostApplicationLifetime lifetime,
    ILogger<AuditLogRetention> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    private readonly SemaphoreSlim _trigger = new(0, 1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // The database is migrated before the host starts (Program.cs); start once it is up.
        var started = new TaskCompletionSource();
        using (lifetime.ApplicationStarted.Register(() => started.TrySetResult()))
        using (stoppingToken.Register(() => started.TrySetCanceled(stoppingToken)))
        {
            try
            {
                await started.Task;
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        settings.Changed += OnSettingsChanged;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await CleanupAsync(stoppingToken);
                try
                {
                    await _trigger.WaitAsync(Interval, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
        finally
        {
            settings.Changed -= OnSettingsChanged;
        }
    }

    private void OnSettingsChanged(string key)
    {
        if (key != LogSettings.Key)
            return;
        try
        {
            _trigger.Release();
        }
        catch (SemaphoreFullException)
        {
            // A cleanup is already pending.
        }
    }

    private async Task CleanupAsync(CancellationToken cancellationToken)
    {
        try
        {
            var days = Math.Clamp((await settings.GetAsync<LogSettings>(cancellationToken)).RetentionDays, 1, LogSettings.MaxRetentionDays);
            var cutoff = DateTime.UtcNow.AddDays(-days);

            using var scope = scopeFactory.CreateScope();
            var deleted = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().AuditLogEntries
                .Where(e => e.Timestamp < cutoff)
                .ExecuteDeleteAsync(cancellationToken);
            if (deleted > 0)
                logger.LogInformation("Deleted {Count} audit log entries older than {Days} days.", deleted, days);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Audit log retention cleanup failed.");
        }
    }
}

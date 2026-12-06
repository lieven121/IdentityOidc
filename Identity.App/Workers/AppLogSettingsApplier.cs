using Identity.App.Services;
using Identity.App.Services.Logging;
using Identity.App.Services.Settings;

namespace Identity.App.Workers;

/// <summary>
/// Applies LogSettings.AppLogMinimumLevel to the in-memory app log at start-up and whenever the
/// log settings are saved. (The log store cannot depend on SettingsService itself: that would be
/// a cycle through ILogger.)
/// </summary>
[RegisterHostedService]
public class AppLogSettingsApplier(
    SettingsService settings,
    InMemoryLogStore store,
    IHostApplicationLifetime lifetime,
    ILogger<AppLogSettingsApplier> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        // The database is migrated before the host starts (Program.cs), but read after start-up anyway.
        lifetime.ApplicationStarted.Register(Apply);
        settings.Changed += OnChanged;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        settings.Changed -= OnChanged;
        return Task.CompletedTask;
    }

    private void OnChanged(string key)
    {
        if (key == LogSettings.Key)
            Apply();
    }

    private void Apply()
    {
        try
        {
            store.MinimumLevel = settings.Get<LogSettings>().AppLogMinimumLevel;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Could not apply the app log settings.");
        }
    }
}

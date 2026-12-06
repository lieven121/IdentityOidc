using Identity.App.Services.Logging;

namespace Identity.App.Hosting;

public static class LoggingConfig
{
    /// <summary>
    /// Keeps the last log entries in memory for the admin center (App logs). The level is
    /// LogSettings.AppLogMinimumLevel, on top of the Logging:LogLevel filters: an entry filtered
    /// out there never reaches this buffer either.
    /// </summary>
    public static IHostApplicationBuilder ConfigureInMemoryLogging(this IHostApplicationBuilder app)
    {
        app.Services.AddSingleton<InMemoryLogStore>();
        app.Logging.Services.AddSingleton<ILoggerProvider, InMemoryLoggerProvider>();
        return app;
    }
}

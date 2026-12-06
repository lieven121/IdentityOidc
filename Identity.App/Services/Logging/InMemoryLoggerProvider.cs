using System.Diagnostics;

namespace Identity.App.Services.Logging;

/// <summary>Writes log entries to the <see cref="InMemoryLogStore"/> (Hosting/LoggingConfig).</summary>
[ProviderAlias("InMemory")]
public sealed class InMemoryLoggerProvider(InMemoryLogStore store) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new InMemoryLogger(store, categoryName);

    public void Dispose()
    {
    }

    private sealed class InMemoryLogger(InMemoryLogStore store, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None && logLevel >= store.MinimumLevel;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;

            string message;
            try
            {
                message = formatter(state, exception);
            }
            catch (Exception formatException)
            {
                message = $"(message could not be formatted: {formatException.Message})";
            }

            store.Add(logLevel, category, eventId, message, exception, Activity.Current?.TraceId.ToString());
        }
    }
}

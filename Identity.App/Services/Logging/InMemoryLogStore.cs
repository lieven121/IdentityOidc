using Identity.App.Services.Settings;

namespace Identity.App.Services.Logging;

/// <summary>One entry of the in-memory app log.</summary>
public sealed record AppLogEntry(
    long Id,
    DateTime Timestamp,
    LogLevel Level,
    string Category,
    int EventId,
    string? EventName,
    string Message,
    string? Exception,
    string? TraceId);

/// <summary>
/// A ring buffer with the last log entries (AdminLogs:AppLogCapacity, default 2000) at or above
/// <see cref="MinimumLevel"/> (LogSettings.AppLogMinimumLevel, applied by
/// Workers/AppLogSettingsApplier). Filled by <see cref="InMemoryLoggerProvider"/>; shown in the
/// admin center (App logs). Lost on restart by design.
/// </summary>
public sealed class InMemoryLogStore
{
    private const int MaxMessageLength = 8_000;
    private const int MaxExceptionLength = 16_000;

    private readonly AppLogEntry?[] _buffer;
    private readonly Lock _lock = new();
    private long _nextId = 1;
    private int _start;
    private int _count;

    public InMemoryLogStore(IConfiguration configuration)
    {
        var section = configuration.GetSection(LogSettings.SectionName);
        Capacity = Math.Clamp(section.GetValue<int?>("AppLogCapacity") ?? LogSettings.DefaultAppLogCapacity, 100, 100_000);
        _buffer = new AppLogEntry?[Capacity];
        MinimumLevel = LogSettings.FromConfiguration(configuration).AppLogMinimumLevel;
    }

    public int Capacity { get; }

    public LogLevel MinimumLevel { get; set; }

    public void Add(LogLevel level, string category, EventId eventId, string message, Exception? exception, string? traceId)
    {
        lock (_lock)
        {
            var entry = new AppLogEntry(
                _nextId++,
                DateTime.UtcNow,
                level,
                category,
                eventId.Id,
                eventId.Name,
                Truncate(message, MaxMessageLength)!,
                Truncate(exception?.ToString(), MaxExceptionLength),
                traceId);

            _buffer[(_start + _count) % Capacity] = entry;
            if (_count < Capacity)
                _count++;
            else
                _start = (_start + 1) % Capacity;
        }
    }

    /// <summary>The entries, newest first.</summary>
    public List<AppLogEntry> Snapshot()
    {
        lock (_lock)
        {
            var result = new List<AppLogEntry>(_count);
            for (var i = _count - 1; i >= 0; i--)
                result.Add(_buffer[(_start + i) % Capacity]!);
            return result;
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            Array.Clear(_buffer);
            _start = 0;
            _count = 0;
        }
    }

    private static string? Truncate(string? value, int maxLength)
        => value == null || value.Length <= maxLength ? value : value[..maxLength] + "...";
}

using System.Threading.Channels;
using Identity.App.Data;

namespace Identity.App.Services;

/// <summary>
/// The audit events waiting to be written by Workers/AuditLogWriter. Bounded: when the database
/// cannot keep up, the oldest waiting events are dropped (they are still in the ILogger output).
/// </summary>
[RegisterSingleton]
public class AuditLogQueue
{
    public const int Capacity = 10_000;

    private readonly Channel<AuditLogEntry> _channel;
    private long _dropped;

    public AuditLogQueue()
    {
        _channel = Channel.CreateBounded<AuditLogEntry>(
            new BoundedChannelOptions(Capacity)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = false,
            },
            _ => Interlocked.Increment(ref _dropped));
    }

    public ChannelReader<AuditLogEntry> Reader => _channel.Reader;

    public void Enqueue(AuditLogEntry entry) => _channel.Writer.TryWrite(entry);

    /// <summary>The number of events dropped since the last call, and resets it.</summary>
    public long TakeDroppedCount() => Interlocked.Exchange(ref _dropped, 0);
}

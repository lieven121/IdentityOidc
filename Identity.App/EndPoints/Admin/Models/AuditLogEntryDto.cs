using Identity.App.Data;

namespace Identity.App.EndPoints.Admin.Models;

public class AuditLogEntryDto
{
    public long Id { get; set; }

    /// <summary>UTC.</summary>
    public DateTime Timestamp { get; set; }

    public int EventId { get; set; }
    public required string EventName { get; set; }
    public AuditCategory Category { get; set; }
    public bool Success { get; set; }
    public string? UserId { get; set; }
    public string? UserEmail { get; set; }
    public string? ActorUserId { get; set; }

    /// <summary>The current email of <see cref="ActorUserId"/>.</summary>
    public string? ActorEmail { get; set; }

    public string? ActorClientId { get; set; }
    public string? ClientId { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public string? Detail { get; set; }
}

/// <summary>A SecurityEvent, for the event filter.</summary>
public class AuditEventInfo
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public AuditCategory Category { get; set; }
}

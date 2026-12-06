using System.ComponentModel.DataAnnotations;

namespace Identity.App.Data;

/// <summary>The group of a <see cref="Services.SecurityEvent"/>, derived from its id (1000s, 1100s, ...).</summary>
public enum AuditCategory
{
    SignIn = 0,
    Token = 1,
    Account = 2,
    Admin = 3,
    Mail = 4,
    Deactivation = 5,
}

/// <summary>
/// A persisted <see cref="Services.SecurityAudit"/> event, written in batches by
/// Workers/AuditLogWriter and deleted after LogSettings.RetentionDays.
/// </summary>
public class AuditLogEntry
{
    public long Id { get; set; }

    /// <summary>UTC.</summary>
    public DateTime Timestamp { get; set; }

    /// <summary>The numeric <see cref="Services.SecurityEvent"/>.</summary>
    public int EventId { get; set; }

    [MaxLength(100)]
    public string EventName { get; set; } = null!;

    public AuditCategory Category { get; set; }

    public bool Success { get; set; }

    /// <summary>The user the event is about.</summary>
    [MaxLength(450)]
    public string? UserId { get; set; }

    /// <summary>The email of <see cref="UserId"/> when the event was written.</summary>
    [MaxLength(256)]
    public string? UserEmail { get; set; }

    /// <summary>The signed-in user who caused the event (an admin, or the user themselves).</summary>
    [MaxLength(450)]
    public string? ActorUserId { get; set; }

    /// <summary>The machine-to-machine client who caused the event (External API).</summary>
    [MaxLength(100)]
    public string? ActorClientId { get; set; }

    /// <summary>The application involved (sign-in to, token for, application edited).</summary>
    [MaxLength(100)]
    public string? ClientId { get; set; }

    [MaxLength(64)]
    public string? IpAddress { get; set; }

    [MaxLength(512)]
    public string? UserAgent { get; set; }

    [MaxLength(2000)]
    public string? Detail { get; set; }
}

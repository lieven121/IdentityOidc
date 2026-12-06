using Identity.App.Data;
using Microsoft.AspNetCore.Mvc;

namespace Identity.App.EndPoints.Admin.Models;

/// <summary>
/// Audit log search: the body of logs/audit/search, the query string of logs/audit/export.
/// Every filter is optional; text filters are case-insensitive "contains".
/// </summary>
public class AuditLogFilter
{
    /// <summary>From this moment (inclusive, UTC).</summary>
    [FromQuery]
    public DateTime? From { get; set; }

    /// <summary>Until this moment (exclusive, UTC).</summary>
    [FromQuery]
    public DateTime? To { get; set; }

    [FromQuery]
    public AuditCategory[]? Categories { get; set; }

    /// <summary>Event names (SecurityEvent), e.g. LoginFailed.</summary>
    [FromQuery]
    public string[]? Events { get; set; }

    [FromQuery]
    public bool? Success { get; set; }

    /// <summary>Exactly this user id.</summary>
    [FromQuery]
    public string? UserId { get; set; }

    /// <summary>The user's email or id contains this text.</summary>
    [FromQuery]
    public string? User { get; set; }

    /// <summary>The application (or the acting client) contains this text.</summary>
    [FromQuery]
    public string? ClientId { get; set; }

    /// <summary>The IP address starts with this text.</summary>
    [FromQuery]
    public string? IpAddress { get; set; }

    /// <summary>Free text: event, user, client, IP, user agent or detail.</summary>
    [FromQuery]
    public string? Search { get; set; }

    [FromQuery]
    public int? Page { get; set; }

    /// <summary>Default 25, at most 200.</summary>
    [FromQuery]
    public int? PageSize { get; set; }

    [FromQuery]
    public AuditLogSortField? SortBy { get; set; }

    /// <summary>Default true (newest first).</summary>
    [FromQuery]
    public bool? SortDescending { get; set; }
}

public enum AuditLogSortField
{
    Timestamp,
    EventName,
    Category,
    Success,
    UserEmail,
    ClientId,
    IpAddress,
}

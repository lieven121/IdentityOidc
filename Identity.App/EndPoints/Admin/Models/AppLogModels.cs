using Microsoft.AspNetCore.Mvc;

namespace Identity.App.EndPoints.Admin.Models;

/// <summary>App log search (in-memory buffer): body of logs/app/search, query of logs/app/export.</summary>
public class AppLogFilter
{
    /// <summary>This level and above.</summary>
    [FromQuery]
    public LogLevel? MinLevel { get; set; }

    /// <summary>The logger category contains this text.</summary>
    [FromQuery]
    public string? Category { get; set; }

    /// <summary>The message, exception or category contains this text.</summary>
    [FromQuery]
    public string? Search { get; set; }

    [FromQuery]
    public int? Page { get; set; }

    /// <summary>Default 50, at most 500.</summary>
    [FromQuery]
    public int? PageSize { get; set; }
}

public class AppLogEntryDto
{
    public long Id { get; set; }

    /// <summary>UTC.</summary>
    public DateTime Timestamp { get; set; }

    public LogLevel Level { get; set; }
    public required string Category { get; set; }
    public int EventId { get; set; }
    public string? EventName { get; set; }
    public required string Message { get; set; }
    public string? Exception { get; set; }
    public string? TraceId { get; set; }
}

/// <summary>The log settings (admin center, Settings > Logs) and their appsettings defaults.</summary>
public class LogSettingsDto
{
    public int RetentionDays { get; set; }
    public LogLevel AppLogMinimumLevel { get; set; }
    public int DefaultRetentionDays { get; set; }
    public LogLevel DefaultAppLogMinimumLevel { get; set; }

    /// <summary>How many app log entries are kept in memory (AdminLogs:AppLogCapacity).</summary>
    public int AppLogCapacity { get; set; }

    public DateTime? UpdatedAt { get; set; }
}

public class SaveLogSettingsDto
{
    public int RetentionDays { get; set; }
    public LogLevel AppLogMinimumLevel { get; set; }
}

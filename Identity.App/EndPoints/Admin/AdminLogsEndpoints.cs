using Identity.App.EndPoints.Admin.Models;
using Identity.App.Helpers;
using Identity.App.Models;
using Identity.App.Services;
using Identity.App.Services.Logging;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Identity.App.EndPoints.Admin;

/// <summary>Admin center, Monitoring: the persisted audit log and the in-memory app log.</summary>
public static class AdminLogsEndpoints
{
    public const int MaxAppLogPageSize = 500;

    /// <summary>Mapped on the Admin group (AdminEndpoints), which requires the Admin role.</summary>
    public static RouteGroupBuilder MapAdminLogsEndpoints(this RouteGroupBuilder group)
    {
        group.MapPost("logs/audit/search", SearchAuditLogsHandler)
            .WithName("Admin/SearchAuditLogs");

        group.MapGet("logs/audit/export", ExportAuditLogsHandler)
            .WithName("Admin/ExportAuditLogs")
            .Produces(StatusCodes.Status200OK, contentType: "text/csv");

        group.MapGet("logs/audit/events", GetAuditEventsHandler)
            .WithName("Admin/GetAuditEvents");

        group.MapPost("logs/app/search", SearchAppLogsHandler)
            .WithName("Admin/SearchAppLogs");

        group.MapGet("logs/app/export", ExportAppLogsHandler)
            .WithName("Admin/ExportAppLogs")
            .Produces(StatusCodes.Status200OK, contentType: "text/csv");

        group.MapDelete("logs/app", ClearAppLogsHandler)
            .WithName("Admin/ClearAppLogs");

        return group;
    }

    private static async Task<Ok<ResultPage<AuditLogEntryDto>>> SearchAuditLogsHandler(
        [FromBody] AuditLogFilter filter,
        AuditLogService auditLog,
        CancellationToken cancellationToken)
        => TypedResults.Ok(await auditLog.SearchAsync(filter, cancellationToken));

    private static async Task<FileContentHttpResult> ExportAuditLogsHandler(
        [AsParameters] AuditLogFilter filter,
        AuditLogService auditLog,
        CancellationToken cancellationToken)
        => TypedResults.File(await auditLog.ExportCsvAsync(filter, cancellationToken), Csv.ContentType, Csv.FileName("audit-log"));

    private static Ok<List<AuditEventInfo>> GetAuditEventsHandler()
        => TypedResults.Ok(AuditLogService.Events());

    private static Ok<ResultPage<AppLogEntryDto>> SearchAppLogsHandler(
        [FromBody] AppLogFilter filter,
        InMemoryLogStore store)
    {
        var matches = FilterAppLogs(store, filter);
        var pageSize = Math.Clamp(filter.PageSize ?? 50, 1, MaxAppLogPageSize);
        return TypedResults.Ok(new ResultPage<AppLogEntryDto>
        {
            Items = matches.Skip(Math.Max(filter.Page ?? 0, 0) * pageSize).Take(pageSize).Select(ToDto).ToList(),
            TotalCount = matches.Count,
        });
    }

    private static FileContentHttpResult ExportAppLogsHandler(
        [AsParameters] AppLogFilter filter,
        InMemoryLogStore store)
    {
        var csv = new Csv("timestamp", "level", "category", "event_id", "event", "message", "exception", "trace_id");
        foreach (var e in FilterAppLogs(store, filter))
            csv.Row(e.Timestamp, e.Level, e.Category, e.EventId, e.EventName, e.Message, e.Exception, e.TraceId);
        return TypedResults.File(csv.ToBytes(), Csv.ContentType, Csv.FileName("app-log"));
    }

    private static Ok ClearAppLogsHandler(InMemoryLogStore store, ILoggerFactory loggerFactory)
    {
        store.Clear();
        loggerFactory.CreateLogger(typeof(AdminLogsEndpoints)).LogInformation("The in-memory app log was cleared.");
        return TypedResults.Ok();
    }

    private static List<AppLogEntry> FilterAppLogs(InMemoryLogStore store, AppLogFilter filter)
    {
        IEnumerable<AppLogEntry> entries = store.Snapshot();
        if (filter.MinLevel is { } level)
            entries = entries.Where(e => e.Level >= level);
        if (!string.IsNullOrWhiteSpace(filter.Category))
        {
            var category = filter.Category.Trim();
            entries = entries.Where(e => e.Category.Contains(category, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var text = filter.Search.Trim();
            entries = entries.Where(e =>
                e.Message.Contains(text, StringComparison.OrdinalIgnoreCase)
                || e.Category.Contains(text, StringComparison.OrdinalIgnoreCase)
                || (e.Exception?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false)
                || (e.TraceId?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false));
        }
        return entries.ToList();
    }

    private static AppLogEntryDto ToDto(AppLogEntry e) => new()
    {
        Id = e.Id,
        Timestamp = e.Timestamp,
        Level = e.Level,
        Category = e.Category,
        EventId = e.EventId,
        EventName = e.EventName,
        Message = e.Message,
        Exception = e.Exception,
        TraceId = e.TraceId,
    };
}

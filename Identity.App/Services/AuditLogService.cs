using Identity.App.Data;
using Identity.App.EndPoints.Admin.Models;
using Identity.App.Helpers;
using Identity.App.Models;
using Microsoft.EntityFrameworkCore;

namespace Identity.App.Services;

/// <summary>Reads the persisted audit log (AuditLogEntries): search, export and event list.</summary>
[RegisterScoped]
public class AuditLogService(ApplicationDbContext db)
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 200;
    public const int MaxExportRows = 100_000;

    /// <summary>The entries matching the filter, unsorted and unpaged. Reusable for counts and charts.</summary>
    public IQueryable<AuditLogEntry> Query(AuditLogFilter? filter)
    {
        var query = db.AuditLogEntries.AsNoTracking();
        if (filter == null)
            return query;

        if (filter.From is { } from)
        {
            from = ToUtc(from);
            query = query.Where(e => e.Timestamp >= from);
        }
        if (filter.To is { } to)
        {
            to = ToUtc(to);
            query = query.Where(e => e.Timestamp < to);
        }
        if (filter.Categories is { Length: > 0 } categories)
            query = query.Where(e => categories.Contains(e.Category));
        if (filter.Events is { Length: > 0 } events)
            query = query.Where(e => events.Contains(e.EventName));
        if (filter.Success is { } success)
            query = query.Where(e => e.Success == success);
        if (!string.IsNullOrWhiteSpace(filter.UserId))
            query = query.Where(e => e.UserId == filter.UserId);
        if (Like(filter.User) is { } user)
            query = query.Where(e => EF.Functions.Like(e.UserEmail, user, LikeEscape) || EF.Functions.Like(e.UserId, user, LikeEscape));
        if (Like(filter.ClientId) is { } client)
            query = query.Where(e => EF.Functions.Like(e.ClientId, client, LikeEscape) || EF.Functions.Like(e.ActorClientId, client, LikeEscape));
        if (!string.IsNullOrWhiteSpace(filter.IpAddress))
        {
            var ip = EscapeLike(filter.IpAddress.Trim()) + "%";
            query = query.Where(e => EF.Functions.Like(e.IpAddress, ip, LikeEscape));
        }
        if (Like(filter.Search) is { } text)
        {
            query = query.Where(e =>
                EF.Functions.Like(e.EventName, text, LikeEscape)
                || EF.Functions.Like(e.UserEmail, text, LikeEscape)
                || EF.Functions.Like(e.UserId, text, LikeEscape)
                || EF.Functions.Like(e.ClientId, text, LikeEscape)
                || EF.Functions.Like(e.ActorClientId, text, LikeEscape)
                || EF.Functions.Like(e.IpAddress, text, LikeEscape)
                || EF.Functions.Like(e.UserAgent, text, LikeEscape)
                || EF.Functions.Like(e.Detail, text, LikeEscape));
        }
        return query;
    }

    public async Task<ResultPage<AuditLogEntryDto>> SearchAsync(AuditLogFilter filter, CancellationToken cancellationToken = default)
    {
        var query = Query(filter);
        var total = await query.CountAsync(cancellationToken);
        var pageSize = Math.Clamp(filter.PageSize ?? DefaultPageSize, 1, MaxPageSize);
        var entries = await Sort(query, filter)
            .Skip(Math.Max(filter.Page ?? 0, 0) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return new ResultPage<AuditLogEntryDto>
        {
            Items = await ToDtosAsync(entries, cancellationToken),
            TotalCount = total,
        };
    }

    public async Task<byte[]> ExportCsvAsync(AuditLogFilter filter, CancellationToken cancellationToken = default)
    {
        var entries = await Sort(Query(filter), filter).Take(MaxExportRows).ToListAsync(cancellationToken);
        var csv = new Csv("timestamp", "event", "event_id", "category", "success", "user_id", "user_email",
            "actor_user_id", "actor_email", "actor_client_id", "client_id", "ip_address", "user_agent", "detail");
        foreach (var e in await ToDtosAsync(entries, cancellationToken))
        {
            csv.Row(e.Timestamp, e.EventName, e.EventId, e.Category, e.Success, e.UserId, e.UserEmail,
                e.ActorUserId, e.ActorEmail, e.ActorClientId, e.ClientId, e.IpAddress, e.UserAgent, e.Detail);
        }
        return csv.ToBytes();
    }

    /// <summary>Every <see cref="SecurityEvent"/>, for the event filter.</summary>
    public static List<AuditEventInfo> Events() => Enum.GetValues<SecurityEvent>()
        .Select(e => new AuditEventInfo { Id = (int)e, Name = e.ToString(), Category = SecurityAudit.CategoryOf(e) })
        .OrderBy(e => e.Id)
        .ToList();

    private static IQueryable<AuditLogEntry> Sort(IQueryable<AuditLogEntry> query, AuditLogFilter filter)
    {
        var descending = filter.SortDescending ?? true;
        IOrderedQueryable<AuditLogEntry> sorted = filter.SortBy switch
        {
            AuditLogSortField.EventName => descending ? query.OrderByDescending(e => e.EventName) : query.OrderBy(e => e.EventName),
            AuditLogSortField.Category => descending ? query.OrderByDescending(e => e.Category) : query.OrderBy(e => e.Category),
            AuditLogSortField.Success => descending ? query.OrderByDescending(e => e.Success) : query.OrderBy(e => e.Success),
            AuditLogSortField.UserEmail => descending ? query.OrderByDescending(e => e.UserEmail) : query.OrderBy(e => e.UserEmail),
            AuditLogSortField.ClientId => descending ? query.OrderByDescending(e => e.ClientId) : query.OrderBy(e => e.ClientId),
            AuditLogSortField.IpAddress => descending ? query.OrderByDescending(e => e.IpAddress) : query.OrderBy(e => e.IpAddress),
            _ => descending ? query.OrderByDescending(e => e.Timestamp) : query.OrderBy(e => e.Timestamp),
        };
        // Stable paging: newest id last as tie-breaker.
        return descending ? sorted.ThenByDescending(e => e.Id) : sorted.ThenBy(e => e.Id);
    }

    private async Task<List<AuditLogEntryDto>> ToDtosAsync(List<AuditLogEntry> entries, CancellationToken cancellationToken)
    {
        var actorIds = entries.Where(e => e.ActorUserId != null).Select(e => e.ActorUserId!).Distinct().ToList();
        var actorEmails = actorIds.Count == 0
            ? []
            : await db.Users.AsNoTracking()
                .Where(u => actorIds.Contains(u.Id))
                .Select(u => new { u.Id, u.Email })
                .ToDictionaryAsync(u => u.Id, u => u.Email, cancellationToken);

        return entries.Select(e => new AuditLogEntryDto
        {
            Id = e.Id,
            Timestamp = DateTime.SpecifyKind(e.Timestamp, DateTimeKind.Utc),
            EventId = e.EventId,
            EventName = e.EventName,
            Category = e.Category,
            Success = e.Success,
            UserId = e.UserId,
            UserEmail = e.UserEmail,
            ActorUserId = e.ActorUserId,
            ActorEmail = e.ActorUserId == null ? null : actorEmails.GetValueOrDefault(e.ActorUserId),
            ActorClientId = e.ActorClientId,
            ClientId = e.ClientId,
            IpAddress = e.IpAddress,
            UserAgent = e.UserAgent,
            Detail = e.Detail,
        }).ToList();
    }

    private const string LikeEscape = "\\";

    private static string? Like(string? text)
        => string.IsNullOrWhiteSpace(text) ? null : "%" + EscapeLike(text.Trim()) + "%";

    private static string EscapeLike(string text)
        => text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => value.ToUniversalTime(),
        DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        _ => value,
    };
}

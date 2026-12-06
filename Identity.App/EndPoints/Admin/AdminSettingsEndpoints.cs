using Identity.App.EndPoints.Admin.Models;
using Identity.App.Services;
using Identity.App.Services.Logging;
using Identity.App.Services.Settings;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Identity.App.EndPoints.Admin;

/// <summary>
/// Admin center settings (Services/SettingsService). One GET/PUT pair per section:
/// settings/{section}. Never return a secret; report whether it is set instead.
/// </summary>
public static class AdminSettingsEndpoints
{
    /// <summary>Mapped on the Admin group (AdminEndpoints), which requires the Admin role.</summary>
    public static RouteGroupBuilder MapAdminSettingsEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("settings/logs", GetLogSettingsHandler)
            .WithName("Admin/GetLogSettings");

        group.MapPut("settings/logs", SaveLogSettingsHandler)
            .WithName("Admin/SaveLogSettings");

        return group;
    }

    private static async Task<Ok<LogSettingsDto>> GetLogSettingsHandler(
        SettingsService settings,
        InMemoryLogStore store,
        CancellationToken cancellationToken)
        => TypedResults.Ok(ToDto(await settings.GetSnapshotAsync<LogSettings>(cancellationToken), store));

    private static async Task<Results<Ok<LogSettingsDto>, BadRequest<string>>> SaveLogSettingsHandler(
        [FromBody] SaveLogSettingsDto dto,
        SettingsService settings,
        InMemoryLogStore store,
        ApiMessages messages,
        CancellationToken cancellationToken)
    {
        if (dto.RetentionDays is < 1 or > LogSettings.MaxRetentionDays)
            return TypedResults.BadRequest(messages.Get("settings.logs.retention-range", 1, LogSettings.MaxRetentionDays));
        if (!Enum.IsDefined(dto.AppLogMinimumLevel) || dto.AppLogMinimumLevel == LogLevel.None)
            return TypedResults.BadRequest(messages.Get("settings.logs.invalid-level"));

        await settings.SetAsync(new LogSettings
        {
            RetentionDays = dto.RetentionDays,
            AppLogMinimumLevel = dto.AppLogMinimumLevel,
        }, cancellationToken);
        return TypedResults.Ok(ToDto(await settings.GetSnapshotAsync<LogSettings>(cancellationToken), store));
    }

    private static LogSettingsDto ToDto(SettingsSnapshot<LogSettings> snapshot, InMemoryLogStore store) => new()
    {
        RetentionDays = snapshot.Effective.RetentionDays,
        AppLogMinimumLevel = snapshot.Effective.AppLogMinimumLevel,
        DefaultRetentionDays = snapshot.Defaults.RetentionDays,
        DefaultAppLogMinimumLevel = snapshot.Defaults.AppLogMinimumLevel,
        AppLogCapacity = store.Capacity,
        UpdatedAt = snapshot.UpdatedAt is { } updatedAt ? DateTime.SpecifyKind(updatedAt, DateTimeKind.Utc) : null,
    };
}

using Identity.App.EndPoints.Admin.Models;
using Identity.App.Helpers;
using Identity.App.Services;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Identity.App.EndPoints.Admin;

/// <summary>Admin center, Users: the user detail page (sessions, grants, passkeys, delete) and CSV import/export.</summary>
public static class AdminUsersEndpoints
{
    // The file plus the multipart overhead.
    private const long MaxUploadBytes = UserImportExportService.MaxImportBytes + 64 * 1024;

    /// <summary>Mapped on the Admin group (AdminEndpoints), which requires the Admin role.</summary>
    public static RouteGroupBuilder MapAdminUsersEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("users/{userId}/detail", GetUserDetailHandler)
            .WithName("Admin/GetUserDetail");

        group.MapPut("users/{userId}/language", SetUserLanguageHandler)
            .WithName("Admin/SetUserLanguage");

        group.MapGet("users/{userId}/authorizations", GetUserAuthorizationsHandler)
            .WithName("Admin/GetUserAuthorizations");

        group.MapDelete("users/{userId}/authorizations/{authorizationId}", RevokeUserAuthorizationHandler)
            .WithName("Admin/RevokeUserAuthorization");

        group.MapPost("users/{userId}/sessions/revoke", RevokeUserSessionsHandler)
            .WithName("Admin/RevokeUserSessions");

        group.MapDelete("users/{userId}/passkeys/{passkeyId}", RemoveUserPasskeyHandler)
            .WithName("Admin/RemoveUserPasskey");

        group.MapDelete("users/{userId}", DeleteUserHandler)
            .WithName("Admin/DeleteUser");

        group.MapPost("users/bulk/delete", BulkDeleteUsersHandler)
            .WithName("Admin/BulkDeleteUsers");

        group.MapGet("users/export", ExportUsersHandler)
            .WithName("Admin/ExportUsers")
            .Produces(StatusCodes.Status200OK, contentType: "text/csv");

        // Multipart uploads. Antiforgery tokens aren't used by the SPA; the admin cookie is
        // SameSite=Lax, so a cross-site form post doesn't carry it.
        group.MapPost("users/import/preview", PreviewImportHandler)
            .WithName("Admin/PreviewUserImport")
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxUploadBytes))
            .WithFormOptions(multipartBodyLengthLimit: MaxUploadBytes);

        group.MapPost("users/import", ImportUsersHandler)
            .WithName("Admin/ImportUsers")
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxUploadBytes))
            .WithFormOptions(multipartBodyLengthLimit: MaxUploadBytes);

        return group;
    }

    private static async Task<Results<Ok<UserDetailDto>, NotFound>> GetUserDetailHandler(
        [FromRoute] string userId,
        UserAdminService userAdmin,
        CancellationToken cancellationToken)
        => await userAdmin.GetDetailAsync(userId, cancellationToken) is { } detail
            ? TypedResults.Ok(detail)
            : TypedResults.NotFound();

    private static async Task<Results<Ok, NotFound, BadRequest<string>>> SetUserLanguageHandler(
        [FromRoute] string userId,
        [FromBody] SetUserLanguageDto dto,
        UserAdminService userAdmin,
        ApiMessages messages)
        => await userAdmin.SetLanguageAsync(userId, dto.Language) switch
        {
            null => TypedResults.Ok(),
            "user-not-found" => TypedResults.NotFound(),
            "unsupported" => TypedResults.BadRequest(messages.Get("language.unsupported", dto.Language)),
            _ => TypedResults.BadRequest(messages.Get("user.update-failed")),
        };

    private static async Task<Results<Ok<List<UserAuthorizationDto>>, NotFound>> GetUserAuthorizationsHandler(
        [FromRoute] string userId,
        UserAdminService userAdmin,
        CancellationToken cancellationToken)
        => await userAdmin.GetAuthorizationsAsync(userId, cancellationToken) is { } authorizations
            ? TypedResults.Ok(authorizations)
            : TypedResults.NotFound();

    private static async Task<Results<Ok, NotFound>> RevokeUserAuthorizationHandler(
        [FromRoute] string userId,
        [FromRoute] string authorizationId,
        UserAdminService userAdmin,
        CancellationToken cancellationToken)
        => await userAdmin.RevokeAuthorizationAsync(userId, authorizationId, cancellationToken)
            ? TypedResults.Ok()
            : TypedResults.NotFound();

    private static async Task<Results<Ok<RevokeSessionsResultDto>, NotFound>> RevokeUserSessionsHandler(
        [FromRoute] string userId,
        UserAdminService userAdmin,
        CancellationToken cancellationToken)
        => await userAdmin.RevokeAllSessionsAsync(userId, cancellationToken) is { } result
            ? TypedResults.Ok(result)
            : TypedResults.NotFound();

    private static async Task<Results<Ok, NotFound>> RemoveUserPasskeyHandler(
        [FromRoute] string userId,
        [FromRoute] string passkeyId,
        UserAdminService userAdmin)
        => await userAdmin.RemovePasskeyAsync(userId, passkeyId) ? TypedResults.Ok() : TypedResults.NotFound();

    private static async Task<Results<Ok, NotFound, Conflict<string>>> DeleteUserHandler(
        [FromRoute] string userId,
        UserAdminService userAdmin,
        ApiMessages messages,
        CancellationToken cancellationToken)
        => await userAdmin.DeleteAsync(userId, cancellationToken) switch
        {
            null => TypedResults.Ok(),
            "user-not-found" => TypedResults.NotFound(),
            "own-account" => TypedResults.Conflict(messages.Get("delete.own-account")),
            "config-managed" => TypedResults.Conflict(messages.Get("delete.config-managed")),
            _ => TypedResults.Conflict(messages.Get("delete.failed")),
        };

    private static async Task<Results<Ok<List<BulkUserResultDto>>, BadRequest<string>>> BulkDeleteUsersHandler(
        [FromBody] BulkUsersDto dto,
        UserAdminService userAdmin,
        ApiMessages messages,
        CancellationToken cancellationToken)
    {
        if (dto.UserIds.Count == 0)
            return TypedResults.BadRequest(messages.Get("bulk.select-users"));
        if (dto.UserIds.Count > UserManagementService.MaxBulkUsers)
            return TypedResults.BadRequest(messages.Get("bulk.too-many-users", UserManagementService.MaxBulkUsers));
        return TypedResults.Ok(await userAdmin.BulkDeleteAsync(dto, cancellationToken));
    }

    private static async Task<FileContentHttpResult> ExportUsersHandler(
        [AsParameters] UsersExportFilter filter,
        UserImportExportService importExport,
        CancellationToken cancellationToken)
        => TypedResults.File(await importExport.ExportCsvAsync(filter.ToUsersFilter(), cancellationToken), Csv.ContentType, Csv.FileName("users"));

    private static async Task<Results<Ok<UserImportPreviewDto>, BadRequest<string>>> PreviewImportHandler(
        IFormFile file,
        [FromForm] bool? sendInvite,
        UserImportExportService importExport,
        ApiMessages messages,
        CancellationToken cancellationToken)
    {
        try
        {
            return TypedResults.Ok(await importExport.PreviewAsync(file, sendInvite ?? false, cancellationToken));
        }
        catch (UserImportException e)
        {
            return TypedResults.BadRequest(messages.Get(e.Code, e.Args));
        }
    }

    private static async Task<Results<Ok<UserImportResultDto>, BadRequest<string>>> ImportUsersHandler(
        IFormFile file,
        [FromForm] bool? sendInvite,
        UserImportExportService importExport,
        ApiMessages messages,
        CancellationToken cancellationToken)
    {
        try
        {
            return TypedResults.Ok(await importExport.ImportAsync(file, sendInvite ?? false, cancellationToken));
        }
        catch (UserImportException e)
        {
            return TypedResults.BadRequest(messages.Get(e.Code, e.Args));
        }
    }
}

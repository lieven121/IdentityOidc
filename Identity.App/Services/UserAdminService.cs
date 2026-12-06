using Identity.App.Data;
using Identity.App.EndPoints.Admin.Models;
using Identity.App.EndPoints.Users.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Identity.App.Services;

/// <summary>
/// The admin user detail page: details, sessions and grants (OpenIddict authorizations and
/// tokens), passkeys, language and delete. Lists, roles and deactivation stay in
/// <see cref="UserManagementService"/> and <see cref="UserDeactivationService"/>.
/// </summary>
[RegisterScoped]
public class UserAdminService(
    UserManager<ApplicationUser> userManager,
    UserManagementService userManagement,
    TwoFactorPolicy twoFactorPolicy,
    AuditLogService auditLog,
    ConfigEntries configEntries,
    ServerTranslations translations,
    IOpenIddictApplicationManager applicationManager,
    IOpenIddictAuthorizationManager authorizationManager,
    IOpenIddictTokenManager tokenManager,
    IHttpContextAccessor httpContextAccessor,
    SecurityAudit audit)
{
    /// <summary>The detail page data, or null when the user doesn't exist.</summary>
    public async Task<UserDetailDto?> GetDetailAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user == null)
            return null;

        var created = await auditLog.Query(new AuditLogFilter { UserId = user.Id, Events = [nameof(SecurityEvent.UserCreated)], Success = true })
            .OrderBy(e => e.Timestamp)
            .Select(e => (DateTime?)e.Timestamp)
            .FirstOrDefaultAsync(cancellationToken);
        var lastSignIn = await auditLog.Query(new AuditLogFilter { UserId = user.Id, Events = [nameof(SecurityEvent.LoginSucceeded)] })
            .OrderByDescending(e => e.Timestamp)
            .Select(e => new { e.Timestamp, e.IpAddress })
            .FirstOrDefaultAsync(cancellationToken);

        var passkeys = await userManager.GetPasskeysAsync(user);

        return new UserDetailDto
        {
            User = await userManagement.ToDtoAsync(user),
            CreatedAt = AsUtc(created),
            LastSignInAt = AsUtc(lastSignIn?.Timestamp),
            LastSignInIp = lastSignIn?.IpAddress,
            LockoutEnd = user.LockoutEnd is { } end && end > DateTimeOffset.UtcNow ? end : null,
            AccessFailedCount = user.AccessFailedCount,
            DeactivatedAt = user.DeactivatedAt,
            HasPassword = user.PasswordHash != null,
            ConfigManaged = configEntries.IsConfigUser(user.Email),
            IsCurrentUser = user.Id == CurrentUserId(),
            TwoFactorRequired = await twoFactorPolicy.IsRequiredAsync(user),
            TwoFactor = (await userManagement.GetTwoFactorStatusAsync(user))!,
            Passkeys = passkeys
                .OrderBy(p => p.CreatedAt)
                .Select(p => new PasskeyDto
                {
                    Id = WebEncoders.Base64UrlEncode(p.CredentialId),
                    Name = p.Name,
                    CreatedAt = p.CreatedAt,
                    IsBackedUp = p.IsBackedUp,
                })
                .ToList(),
            Languages = [.. translations.Languages],
        };
    }

    /// <summary>The user's OpenIddict authorizations, newest first; null when the user doesn't exist.</summary>
    public async Task<List<UserAuthorizationDto>?> GetAuthorizationsAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (await userManager.FindByIdAsync(userId) == null)
            return null;

        var now = DateTimeOffset.UtcNow;
        var applications = new Dictionary<string, (string? ClientId, string? Name)>();
        var result = new List<UserAuthorizationDto>();
        await foreach (var authorization in authorizationManager.FindBySubjectAsync(userId, cancellationToken))
        {
            var id = await authorizationManager.GetIdAsync(authorization, cancellationToken);
            if (id == null)
                continue;

            var applicationId = await authorizationManager.GetApplicationIdAsync(authorization, cancellationToken);
            (string? ClientId, string? Name) application = default;
            if (applicationId != null && !applications.TryGetValue(applicationId, out application))
            {
                var app = await applicationManager.FindByIdAsync(applicationId, cancellationToken);
                application = app == null
                    ? default
                    : (await applicationManager.GetClientIdAsync(app, cancellationToken),
                       await applicationManager.GetDisplayNameAsync(app, cancellationToken));
                applications[applicationId] = application;
            }

            var activeTokens = 0;
            await foreach (var token in tokenManager.FindByAuthorizationIdAsync(id, cancellationToken))
            {
                if (await tokenManager.HasStatusAsync(token, Statuses.Valid, cancellationToken) &&
                    (await tokenManager.GetExpirationDateAsync(token, cancellationToken) is not { } expires || expires > now))
                    activeTokens++;
            }

            result.Add(new UserAuthorizationDto
            {
                Id = id,
                ApplicationId = applicationId,
                ClientId = application.ClientId,
                ApplicationName = application.Name ?? application.ClientId,
                Scopes = [.. await authorizationManager.GetScopesAsync(authorization, cancellationToken)],
                CreatedAt = await authorizationManager.GetCreationDateAsync(authorization, cancellationToken),
                Status = await authorizationManager.GetStatusAsync(authorization, cancellationToken),
                Type = await authorizationManager.GetTypeAsync(authorization, cancellationToken),
                ActiveTokens = activeTokens,
            });
        }

        return result.OrderByDescending(a => a.CreatedAt).ToList();
    }

    /// <summary>Revokes one authorization of the user and its tokens. False when there is no such authorization.</summary>
    public async Task<bool> RevokeAuthorizationAsync(string userId, string authorizationId, CancellationToken cancellationToken = default)
    {
        var authorization = await authorizationManager.FindByIdAsync(authorizationId, cancellationToken);
        if (authorization == null || await authorizationManager.GetSubjectAsync(authorization, cancellationToken) != userId)
            return false;

        var revoked = await authorizationManager.TryRevokeAsync(authorization, cancellationToken);
        var tokens = await tokenManager.RevokeByAuthorizationIdAsync(authorizationId, cancellationToken);
        var applicationId = await authorizationManager.GetApplicationIdAsync(authorization, cancellationToken);
        var app = applicationId == null ? null : await applicationManager.FindByIdAsync(applicationId, cancellationToken);
        var clientId = app == null ? null : await applicationManager.GetClientIdAsync(app, cancellationToken);

        audit.Log(SecurityEvent.AuthorizationRevoked, success: revoked, userId: userId, clientId: clientId,
            detail: $"authorization '{authorizationId}', revoked {tokens} token(s)");
        return true;
    }

    /// <summary>
    /// Ends every session of the user: a new security stamp (cookies and refresh fail at their next
    /// validation) and every authorization and token revoked. Null when the user doesn't exist.
    /// </summary>
    public async Task<RevokeSessionsResultDto?> RevokeAllSessionsAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user == null)
            return null;

        await userManager.UpdateSecurityStampAsync(user);
        var tokens = await tokenManager.RevokeBySubjectAsync(user.Id, cancellationToken);
        var authorizations = await authorizationManager.RevokeBySubjectAsync(user.Id, cancellationToken);

        audit.Log(SecurityEvent.SessionsRevoked, userId: user.Id, userEmail: user.Email,
            detail: $"revoked {tokens} token(s) and {authorizations} authorization(s)");
        return new RevokeSessionsResultDto { Tokens = tokens, Authorizations = authorizations };
    }

    /// <summary>Removes one passkey of the user. False when the user or passkey doesn't exist.</summary>
    public async Task<bool> RemovePasskeyAsync(string userId, string passkeyId)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user == null)
            return false;

        byte[] credentialId;
        try
        {
            credentialId = WebEncoders.Base64UrlDecode(passkeyId);
        }
        catch (FormatException)
        {
            return false;
        }

        var passkey = await userManager.GetPasskeyAsync(user, credentialId);
        if (passkey == null)
            return false;

        var result = await userManager.RemovePasskeyAsync(user, credentialId);
        audit.Log(SecurityEvent.PasskeyRemoved, success: result.Succeeded, userId: user.Id, userEmail: user.Email,
            detail: $"'{passkey.Name}' by an admin");
        return result.Succeeded;
    }

    /// <summary>Sets the user's language. Null when done, else user-not-found or unsupported.</summary>
    public async Task<string?> SetLanguageAsync(string userId, string? language)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user == null)
            return "user-not-found";

        string? resolved = null;
        if (!string.IsNullOrWhiteSpace(language))
        {
            resolved = translations.ResolveLanguage(language);
            if (resolved == null)
                return "unsupported";
        }
        if (resolved == user.Language)
            return null;

        var old = user.Language;
        user.Language = resolved;
        var result = await userManager.UpdateAsync(user);
        audit.Log(SecurityEvent.UserUpdated, success: result.Succeeded, userId: user.Id, userEmail: user.Email,
            detail: $"language '{old}' -> '{resolved}'");
        return result.Succeeded ? null : "failed";
    }

    /// <summary>
    /// Deletes the user after removing their OpenIddict tokens and authorizations (scope blocks
    /// cascade). Refused for the signed-in admin and for configured users. Null when deleted, else
    /// an error code: user-not-found, own-account, config-managed, failed.
    /// </summary>
    public async Task<string?> DeleteAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user == null)
            return "user-not-found";
        if (user.Id == CurrentUserId())
        {
            audit.Log(SecurityEvent.UserDeleted, success: false, userId: user.Id, userEmail: user.Email, detail: "own account");
            return "own-account";
        }
        // The startup worker would recreate it.
        if (configEntries.IsConfigUser(user.Email))
        {
            audit.Log(SecurityEvent.UserDeleted, success: false, userId: user.Id, userEmail: user.Email, detail: "configured user");
            return "config-managed";
        }

        // Revoke first, so nothing issued to the user stays usable if a delete below fails.
        await tokenManager.RevokeBySubjectAsync(user.Id, cancellationToken);
        await authorizationManager.RevokeBySubjectAsync(user.Id, cancellationToken);

        var tokens = new List<object>();
        await foreach (var token in tokenManager.FindBySubjectAsync(user.Id, cancellationToken))
            tokens.Add(token);
        foreach (var token in tokens)
            await tokenManager.DeleteAsync(token, cancellationToken);

        var authorizations = new List<object>();
        await foreach (var authorization in authorizationManager.FindBySubjectAsync(user.Id, cancellationToken))
            authorizations.Add(authorization);
        foreach (var authorization in authorizations)
            await authorizationManager.DeleteAsync(authorization, cancellationToken);

        var result = await userManager.DeleteAsync(user);
        audit.Log(SecurityEvent.UserDeleted, success: result.Succeeded, userId: user.Id, userEmail: user.Email,
            detail: result.Succeeded
                ? $"removed {tokens.Count} token(s) and {authorizations.Count} authorization(s)"
                : string.Join(", ", result.Errors.Select(e => e.Code)));
        return result.Succeeded ? null : "failed";
    }

    public async Task<List<BulkUserResultDto>> BulkDeleteAsync(BulkUsersDto dto, CancellationToken cancellationToken = default)
    {
        var results = new List<BulkUserResultDto>();
        foreach (var userId in dto.UserIds.Distinct().Take(UserManagementService.MaxBulkUsers))
        {
            var error = await DeleteAsync(userId, cancellationToken);
            results.Add(new BulkUserResultDto { UserId = userId, Succeeded = error == null, Error = error });
        }
        return results;
    }

    private string? CurrentUserId()
    {
        var principal = httpContextAccessor.HttpContext?.User;
        return principal == null ? null : userManager.GetUserId(principal);
    }

    private static DateTime? AsUtc(DateTime? value)
        => value is { } v ? DateTime.SpecifyKind(v, DateTimeKind.Utc) : null;
}

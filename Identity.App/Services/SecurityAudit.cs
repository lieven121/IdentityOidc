using Identity.App.Data;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Identity.App.Services;

public enum SecurityEvent
{
    // Authentication
    LoginSucceeded = 1000,
    LoginFailed = 1001,
    LoginLockedOut = 1002,
    LoginTwoFactorFailed = 1003,
    Logout = 1004,

    // OpenID Connect
    AuthorizationGranted = 1100,
    AuthorizationDenied = 1101,
    TokenIssued = 1102,
    TokenRefreshDenied = 1103,

    // Self-service account changes
    PasswordChanged = 1200,
    ProfileUpdated = 1201,
    TwoFactorEnabled = 1202,
    TwoFactorDisabled = 1203,
    RecoveryCodesRegenerated = 1204,
    TwoFactorVerificationFailed = 1205,
    PasskeyAdded = 1206,
    PasskeyRemoved = 1207,

    // Administrative actions (admin UI and External API)
    UserCreated = 1300,
    UserUpdated = 1301,
    PasswordReset = 1302,
    RoleAdded = 1303,
    RoleRemoved = 1304,
    TwoFactorReset = 1305,
    ApplicationRolesUpdated = 1306,
    ApplicationCreated = 1307,
    ApplicationUpdated = 1308,
    ApplicationDeleted = 1309,
    ApplicationSecretChanged = 1310,
    RoleCreated = 1311,
    RoleRenamed = 1312,
    RoleDeleted = 1313,
    UserUnlocked = 1314,
    RoleTwoFactorChanged = 1315,
    SettingsUpdated = 1316,
    UserDeleted = 1317,
    SessionsRevoked = 1318,
    AuthorizationRevoked = 1319,
    UsersImported = 1320,
    UsersExported = 1321,

    // Mail and account recovery
    InviteSent = 1400,
    InviteAccepted = 1401,
    PasswordResetRequested = 1402,
    PasswordResetLinkSent = 1403,
    PasswordResetCompleted = 1404,
    EmailConfirmationSent = 1405,
    EmailConfirmed = 1406,
    TestMailSent = 1407,

    // Deactivation
    UserDeactivated = 1500,
    UserReactivated = 1501,
    UserScopeBlocked = 1502,
    UserScopeUnblocked = 1503,
}

/// <summary>
/// Structured audit trail for security-relevant events. Never pass passwords, codes or tokens.
/// The actor (user or client), IP and user agent are taken from the current request.
/// Each event goes to the log (ILogger) and to the AuditLogEntries table: it is queued
/// (<see cref="AuditLogQueue"/>) and written in batches by Workers/AuditLogWriter, so a request
/// never waits on the insert.
/// </summary>
[RegisterScoped]
public class SecurityAudit(ILogger<SecurityAudit> logger, IHttpContextAccessor httpContextAccessor, AuditLogQueue queue)
{
    public void Log(
        SecurityEvent securityEvent,
        bool success = true,
        string? userId = null,
        string? clientId = null,
        string? detail = null,
        string? userEmail = null)
    {
        var context = httpContextAccessor.HttpContext;
        var principal = context?.User;
        var authenticated = principal?.Identity?.IsAuthenticated == true;
        var actor = authenticated ? principal!.GetClaim(Claims.Subject) : null;
        var actorClientId = authenticated ? principal!.GetClaim(Claims.ClientId) : null;
        clientId ??= actorClientId;
        var remoteIp = context?.Connection.RemoteIpAddress?.ToString();
        var category = CategoryOf(securityEvent);

        // Self-service events (logout, password change, ...) are about the signed-in user.
        if (userId == null && category is AuditCategory.SignIn or AuditCategory.Account)
            userId = actor;

        logger.Log(
            success ? LogLevel.Information : LogLevel.Warning,
            new EventId((int)securityEvent, securityEvent.ToString()),
            "Security audit: {SecurityEvent} {Outcome} user={UserId} actor={Actor} client={ClientId} ip={RemoteIp} {Detail}",
            securityEvent, success ? "succeeded" : "failed", userId, actor, clientId, remoteIp, detail ?? string.Empty);

        queue.Enqueue(new AuditLogEntry
        {
            Timestamp = DateTime.UtcNow,
            EventId = (int)securityEvent,
            EventName = securityEvent.ToString(),
            Category = category,
            Success = success,
            UserId = userId,
            UserEmail = Truncate(userEmail, 256),
            ActorUserId = actor,
            ActorClientId = Truncate(actorClientId, 100),
            ClientId = Truncate(clientId, 100),
            IpAddress = Truncate(remoteIp, 64),
            UserAgent = Truncate(context?.Request.Headers.UserAgent.ToString(), 512),
            Detail = Truncate(detail, 2000),
        });
    }

    /// <summary>The category of an event: its id range (1000s sign-in, 1100s token, ...).</summary>
    public static AuditCategory CategoryOf(SecurityEvent securityEvent) => ((int)securityEvent / 100) switch
    {
        10 => AuditCategory.SignIn,
        11 => AuditCategory.Token,
        12 => AuditCategory.Account,
        13 => AuditCategory.Admin,
        14 => AuditCategory.Mail,
        _ => AuditCategory.Deactivation,
    };

    private static string? Truncate(string? value, int maxLength)
        => string.IsNullOrEmpty(value) ? null : value.Length <= maxLength ? value : value[..maxLength];
}

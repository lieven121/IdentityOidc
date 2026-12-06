using System.Security.Cryptography.X509Certificates;
using Identity.App.Data;
using Identity.App.Email;
using Identity.App.EndPoints.Admin.Models;
using Identity.App.EndPoints.External.Models;
using Identity.App.Models.Consts;
using Identity.App.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace Identity.App.Services;

/// <summary>The admin center dashboard: user counts, sign-ins, certificates, mail and recent admin activity.</summary>
[RegisterScoped]
public class AdminOverviewService(
    UserManagementService userManagement,
    AuditLogService auditLog,
    IOpenIddictApplicationManager applicationManager,
    IOptionsMonitor<OpenIddictServerOptions> serverOptions,
    SettingsService settings,
    MailStatus mailStatus)
{
    public const int Days = 7;
    public const int TopIps = 5;
    public const int RecentActivity = 8;

    private static readonly string[] FailedSignInEvents =
    [
        nameof(SecurityEvent.LoginFailed),
        nameof(SecurityEvent.LoginLockedOut),
        nameof(SecurityEvent.LoginTwoFactorFailed),
    ];

    public async Task<AdminOverviewDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var today = DateTime.UtcNow.Date;
        var from = today.AddDays(-(Days - 1));

        var signIns = new List<SignInDayDto>();
        for (var day = from; day <= today; day = day.AddDays(1))
        {
            signIns.Add(new SignInDayDto
            {
                Date = day,
                Succeeded = await auditLog.Query(new AuditLogFilter { From = day, To = day.AddDays(1), Events = [nameof(SecurityEvent.LoginSucceeded)] }).CountAsync(cancellationToken),
                Failed = await auditLog.Query(new AuditLogFilter { From = day, To = day.AddDays(1), Events = FailedSignInEvents }).CountAsync(cancellationToken),
            });
        }

        var topIps = await auditLog.Query(new AuditLogFilter { From = from, Events = FailedSignInEvents })
            .Where(e => e.IpAddress != null)
            .GroupBy(e => e.IpAddress!)
            .Select(g => new { IpAddress = g.Key, Failures = g.Count(), LastAt = g.Max(e => e.Timestamp) })
            .OrderByDescending(g => g.Failures)
            .ThenBy(g => g.IpAddress)
            .Take(TopIps)
            .ToListAsync(cancellationToken);

        var recent = await auditLog.SearchAsync(new AuditLogFilter
        {
            Categories = [AuditCategory.Admin],
            PageSize = RecentActivity,
        }, cancellationToken);

        var mail = await settings.GetAsync<MailSettings>(cancellationToken);

        return new AdminOverviewDto
        {
            Users = await CountUsersAsync(),
            SignIns = signIns,
            TopFailingIps = topIps
                .Select(g => new FailingIpDto
                {
                    IpAddress = g.IpAddress,
                    Failures = g.Failures,
                    LastAt = DateTime.SpecifyKind(g.LastAt, DateTimeKind.Utc),
                })
                .ToList(),
            Applications = (int)await applicationManager.CountAsync(cancellationToken),
            Certificates = GetCertificates(),
            Mail = new MailStatusDto
            {
                SmtpConfigured = mail.IsSmtpConfigured,
                LastSentAt = mailStatus.LastSentAt,
                LastFailedAt = mailStatus.LastFailedAt,
                LastError = mailStatus.LastError,
                LastAttemptFailed = mailStatus.LastAttemptFailed,
            },
            RecentAdminActivity = [.. recent.Items],
        };
    }

    // The same filters as the users list, so each tile matches the list it links to.
    private async Task<UserCountsDto> CountUsersAsync()
    {
        async Task<int> Count(UserStatusFilter status, string? role = null)
            => await (await userManagement.FilterAsync(new UsersFilter { Status = status, Role = role })).CountAsync();

        return new UserCountsDto
        {
            Total = await Count(UserStatusFilter.All),
            Active = await Count(UserStatusFilter.Active),
            Deactivated = await Count(UserStatusFilter.Deactivated),
            Locked = await Count(UserStatusFilter.Locked),
            WithoutMfa = await Count(UserStatusFilter.NoTwoFactor),
            Unconfirmed = await Count(UserStatusFilter.Unconfirmed),
            PendingInvites = await Count(UserStatusFilter.PendingInvite),
            AdminsWithoutMfa = await Count(UserStatusFilter.NoTwoFactor, Roles.Admin),
        };
    }

    private List<CertificateInfoDto> GetCertificates()
    {
        var options = serverOptions.CurrentValue;
        var keys = options.SigningCredentials.Select(c => ("signing", c.Key))
            .Concat(options.EncryptionCredentials.Select(c => ("encryption", c.Key)));

        var result = new List<CertificateInfoDto>();
        foreach (var (usage, key) in keys)
        {
            var certificate = key is X509SecurityKey x509 ? x509.Certificate : null;
            var info = certificate == null
                ? new CertificateInfoDto { Usage = usage, Subject = key.GetType().Name.Replace("SecurityKey", " key"), Thumbprint = key.KeyId }
                : new CertificateInfoDto
                {
                    Usage = usage,
                    Subject = certificate.GetNameInfo(X509NameType.SimpleName, false) is { Length: > 0 } name ? name : certificate.Subject,
                    Thumbprint = certificate.Thumbprint,
                    NotAfter = certificate.NotAfter.ToUniversalTime(),
                };
            if (!result.Any(r => r.Usage == info.Usage && r.Thumbprint == info.Thumbprint && r.Subject == info.Subject))
                result.Add(info);
        }
        return result;
    }
}

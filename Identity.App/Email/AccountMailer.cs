using System.Text;
using Identity.App.Data;
using Identity.App.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace Identity.App.Email;

/// <summary>
/// Creates the account tokens, builds the SPA links (/accept-invite, /reset-password,
/// /confirm-email) and mails them. Every method returns false instead of throwing when the mail
/// could not be sent, and audit-logs the outcome.
/// </summary>
[RegisterScoped]
public class AccountMailer(
    UserManager<ApplicationUser> userManager,
    IAccountEmailSender sender,
    PublicUrls urls,
    SecurityAudit audit,
    ILogger<AccountMailer> logger)
{
    public const string InvitePath = "/accept-invite";
    public const string ResetPasswordPath = "/reset-password";
    public const string ConfirmEmailPath = "/confirm-email";
    public const string LoginPath = "/login";

    /// <summary>Tokens travel Base64Url-encoded in the links.</summary>
    public static string EncodeToken(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    public static string? DecodeToken(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return null;
        try
        {
            return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    public Task<bool> SendInviteAsync(ApplicationUser user) => SendAsync(user, SecurityEvent.InviteSent, async email =>
    {
        var token = await userManager.GenerateUserTokenAsync(
            user, InviteTokenProvider<ApplicationUser>.ProviderName, InviteTokenProvider<ApplicationUser>.Purpose);
        await sender.SendInviteLinkAsync(user, email, Link(InvitePath, user, token));
    });

    public Task<bool> SendPasswordResetLinkAsync(ApplicationUser user) => SendAsync(user, SecurityEvent.PasswordResetLinkSent, async email =>
    {
        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        await sender.SendPasswordResetLinkAsync(user, email, Link(ResetPasswordPath, user, token));
    });

    public Task<bool> SendEmailConfirmationAsync(ApplicationUser user) => SendAsync(user, SecurityEvent.EmailConfirmationSent, async email =>
    {
        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        await sender.SendConfirmationLinkAsync(user, email, Link(ConfirmEmailPath, user, token));
    });

    public Task<bool> SendAccountCreatedAsync(ApplicationUser user) => SendAsync(user, null, email =>
        sender.SendAccountCreatedAsync(user, email, urls.Build(LoginPath)));

    public Task<bool> SendPasswordResetNoticeAsync(ApplicationUser user) => SendAsync(user, null, email =>
        sender.SendPasswordResetNoticeAsync(user, email, urls.Build(LoginPath)));

    private string Link(string path, ApplicationUser user, string token) => urls.Build(path, new Dictionary<string, string?>
    {
        ["userId"] = user.Id,
        ["code"] = EncodeToken(token),
    });

    private async Task<bool> SendAsync(ApplicationUser user, SecurityEvent? auditEvent, Func<string, Task> send)
    {
        if (string.IsNullOrWhiteSpace(user.Email))
        {
            if (auditEvent is { } failed)
                audit.Log(failed, success: false, userId: user.Id, detail: "no email address");
            return false;
        }

        try
        {
            await send(user.Email);
            if (auditEvent is { } sent)
                audit.Log(sent, userId: user.Id);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send a mail to user {UserId}", user.Id);
            if (auditEvent is { } failed)
                audit.Log(failed, success: false, userId: user.Id, detail: "mail could not be sent");
            return false;
        }
    }
}

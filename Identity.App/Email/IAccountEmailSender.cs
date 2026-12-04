using Identity.App.Data;
using Microsoft.AspNetCore.Identity;

namespace Identity.App.Email;

/// <summary>
/// Account mails, in the user's language. Extends the ASP.NET Identity sender with the mails of
/// this app. Methods throw when the mail can't be sent.
/// </summary>
public interface IAccountEmailSender : IEmailSender<ApplicationUser>
{
    /// <summary>An invitation with a link to choose a password.</summary>
    Task SendInviteLinkAsync(ApplicationUser user, string email, string inviteLink);

    /// <summary>The account is ready (after an invite was accepted).</summary>
    Task SendAccountCreatedAsync(ApplicationUser user, string email, string signInLink);

    /// <summary>An administrator reset the password.</summary>
    Task SendPasswordResetNoticeAsync(ApplicationUser user, string email, string signInLink);
}

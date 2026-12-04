using Identity.App.Data;
using Identity.App.Email.EmailTemplates;
using Identity.App.Services;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Identity.App.Email;

/// <summary>
/// Renders the Razor templates in Email/EmailTemplates with HtmlRenderer and sends them over SMTP
/// (MailKit). Texts come from the server translations (mail namespace) in the user's language.
/// Without Email:Smtp:Host the mail is logged instead of sent.
/// Registered as IAccountEmailSender and IEmailSender&lt;ApplicationUser&gt; (all its interfaces).
/// </summary>
[RegisterScoped]
public class EmailService(
    IOptions<EmailSettings> options,
    ServerTranslations translations,
    IHttpContextAccessor httpContextAccessor,
    IServiceProvider serviceProvider,
    ILoggerFactory loggerFactory,
    ILogger<EmailService> logger) : IAccountEmailSender
{
    private EmailSettings Settings => options.Value;

    public Task SendInviteLinkAsync(ApplicationUser user, string email, string inviteLink)
        => SendAsync<Invite>(user, email, "invite", inviteLink, Settings.InviteLifetimeDays);

    public Task SendPasswordResetLinkAsync(ApplicationUser user, string email, string resetLink)
        => SendAsync<PasswordResetLink>(user, email, "password-reset-link", resetLink);

    public Task SendConfirmationLinkAsync(ApplicationUser user, string email, string confirmationLink)
        => SendAsync<ConfirmEmail>(user, email, "confirm-email", confirmationLink);

    public Task SendAccountCreatedAsync(ApplicationUser user, string email, string signInLink)
        => SendAsync<AccountCreated>(user, email, "account-created", signInLink);

    public Task SendPasswordResetNoticeAsync(ApplicationUser user, string email, string signInLink)
        => SendAsync<PasswordReset>(user, email, "password-reset", signInLink);

    // Part of IEmailSender<TUser>; this app uses links, not codes.
    public Task SendPasswordResetCodeAsync(ApplicationUser user, string email, string resetCode)
        => throw new NotSupportedException("Password reset codes are not used; send a reset link.");

    private async Task SendAsync<TTemplate>(ApplicationUser user, string email, string kind, string link, int lifetimeDays = 1)
        where TTemplate : IComponent
    {
        var culture = translations.ResolveCulture(user, httpContextAccessor.HttpContext);
        var product = Settings.ProductName;
        var subject = translations.Get("mail", $"{kind}.subject", culture, product);

        var model = new EmailModel
        {
            Culture = culture,
            Kind = kind,
            ProductName = product,
            UserName = string.IsNullOrWhiteSpace(user.UserName) ? email : user.UserName,
            Link = link,
            LifetimeDays = lifetimeDays,
        };
        var html = await RenderAsync<TTemplate>(model);

        if (string.IsNullOrWhiteSpace(Settings.Smtp.Host))
        {
            logger.LogWarning(
                "Email not sent (Email:Smtp:Host is not set). To: {To} Subject: {Subject} Link: {Link}",
                email, subject, link);
            return;
        }

        var message = new MimeMessage();
        var from = Settings.From ?? Settings.Smtp.Username ?? "no-reply@localhost";
        message.From.Add(new MailboxAddress(product, from));
        message.To.Add(new MailboxAddress(model.UserName, email));
        message.Subject = subject;
        message.Body = new BodyBuilder
        {
            HtmlBody = html,
            TextBody = $"{subject}\n\n{link}\n",
        }.ToMessageBody();

        using var client = new SmtpClient();
        var security = Enum.TryParse<SecureSocketOptions>(Settings.Smtp.Security, ignoreCase: true, out var parsed)
            ? parsed
            : SecureSocketOptions.Auto;
        await client.ConnectAsync(Settings.Smtp.Host, Settings.Smtp.Port, security);
        if (!string.IsNullOrEmpty(Settings.Smtp.Username))
            await client.AuthenticateAsync(Settings.Smtp.Username, Settings.Smtp.Password ?? "");
        await client.SendAsync(new MailKit.SendRequest(message));
        await client.DisconnectAsync(true);

        logger.LogInformation("Email {Kind} sent to user {UserId}", kind, user.Id);
    }

    private async Task<string> RenderAsync<TTemplate>(EmailModel model) where TTemplate : IComponent
    {
        await using var renderer = new HtmlRenderer(serviceProvider, loggerFactory);
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<TTemplate>(
                ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(EmailTemplateBase.Model)] = model }));
            return output.ToHtmlString();
        });
    }
}

/// <summary>What a mail template shows.</summary>
public class EmailModel
{
    public required string Culture { get; init; }
    /// <summary>The key prefix in the mail namespace, e.g. "invite".</summary>
    public required string Kind { get; init; }
    public required string ProductName { get; init; }
    public required string UserName { get; init; }
    public required string Link { get; init; }
    public int LifetimeDays { get; init; } = 1;
}

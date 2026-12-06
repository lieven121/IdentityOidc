using Identity.App.Data;
using Identity.App.Email.EmailTemplates;
using Identity.App.Services;
using Identity.App.Services.Settings;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MimeKit;

namespace Identity.App.Email;

/// <summary>
/// Renders the Razor templates in Email/EmailTemplates with HtmlRenderer and sends them over SMTP
/// (MailKit). Texts come from the server translations (mail namespace) in the user's language.
/// The SMTP settings are the effective <see cref="MailSettings"/> (admin center, else the Email
/// section of appsettings), read for every mail, so a change applies at once. Without an SMTP host
/// the mail is logged instead of sent.
/// Registered as IAccountEmailSender and IEmailSender&lt;ApplicationUser&gt; (all its interfaces).
/// </summary>
[RegisterScoped]
public class EmailService(
    SettingsService settingsService,
    ServerTranslations translations,
    PublicUrls urls,
    MailStatus status,
    IHttpContextAccessor httpContextAccessor,
    IServiceProvider serviceProvider,
    ILoggerFactory loggerFactory,
    ILogger<EmailService> logger) : IAccountEmailSender
{
    /// <summary>How long a test mail may take before it is reported as failed.</summary>
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(20);

    /// <summary>The mail kinds (key prefix in the mail namespace) and their templates.</summary>
    public static readonly IReadOnlyDictionary<string, Type> Templates = new Dictionary<string, Type>(StringComparer.Ordinal)
    {
        ["invite"] = typeof(Invite),
        ["password-reset-link"] = typeof(PasswordResetLink),
        ["confirm-email"] = typeof(ConfirmEmail),
        ["account-created"] = typeof(AccountCreated),
        ["password-reset"] = typeof(PasswordReset),
        ["test"] = typeof(TestMail),
    };

    public async Task SendInviteLinkAsync(ApplicationUser user, string email, string inviteLink)
        => await SendAsync(user, email, "invite", inviteLink, (await settingsService.GetAsync<SecurityPolicySettings>()).InviteLifetimeDays);

    public Task SendPasswordResetLinkAsync(ApplicationUser user, string email, string resetLink)
        => SendAsync(user, email, "password-reset-link", resetLink);

    public Task SendConfirmationLinkAsync(ApplicationUser user, string email, string confirmationLink)
        => SendAsync(user, email, "confirm-email", confirmationLink);

    public Task SendAccountCreatedAsync(ApplicationUser user, string email, string signInLink)
        => SendAsync(user, email, "account-created", signInLink);

    public Task SendPasswordResetNoticeAsync(ApplicationUser user, string email, string signInLink)
        => SendAsync(user, email, "password-reset", signInLink);

    // Part of IEmailSender<TUser>; this app uses links, not codes.
    public Task SendPasswordResetCodeAsync(ApplicationUser user, string email, string resetCode)
        => throw new NotSupportedException("Password reset codes are not used; send a reset link.");

    /// <summary>A mail kind (a key of <see cref="Templates"/>) with sample data, for the admin center preview.</summary>
    public async Task<RenderedMail> RenderPreviewAsync(string kind, string culture)
    {
        var settings = await settingsService.GetAsync<MailSettings>();
        var baseUrl = urls.TryGetBaseUrl() ?? "https://identity.example.com";
        var path = kind switch
        {
            "invite" => AccountMailer.InvitePath,
            "password-reset-link" => AccountMailer.ResetPasswordPath,
            "confirm-email" => AccountMailer.ConfirmEmailPath,
            _ => AccountMailer.LoginPath,
        };
        var link = path == AccountMailer.LoginPath
            ? baseUrl + path
            : $"{baseUrl}{path}?userId=00000000-0000-0000-0000-000000000000&code=sample";
        var lifetime = kind == "invite" ? (await settingsService.GetAsync<SecurityPolicySettings>()).InviteLifetimeDays : 1;
        var sampleName = translations.Get("mail", "preview.sample-name", culture);
        return await ComposeAsync(kind, culture, settings, sampleName, link, lifetime);
    }

    /// <summary>
    /// Sends a test mail with the given settings (not necessarily saved). Returns null when it was
    /// sent, else the error (SMTP or connection) as text.
    /// </summary>
    public async Task<string?> SendTestAsync(MailSettings settings, string to, string culture, CancellationToken cancellationToken)
    {
        if (!settings.IsSmtpConfigured)
            return translations.Get(ApiMessages.Namespace, "settings.mail.no-host", culture);

        try
        {
            var mail = await ComposeAsync("test", culture, settings, to, urls.TryGetBaseUrl() ?? "", 1);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TestTimeout);
            await DeliverAsync(settings, CreateMessage(settings, mail, to, to), timeout.Token);
            status.RecordSent();
            return null;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            var error = translations.Get(ApiMessages.Namespace, "settings.mail.timeout", culture, (int)TestTimeout.TotalSeconds);
            status.RecordFailed(error);
            return error;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "The test mail could not be sent.");
            var error = ErrorText(exception);
            status.RecordFailed(error);
            return error;
        }
    }

    private async Task SendAsync(ApplicationUser user, string email, string kind, string link, int lifetimeDays = 1)
    {
        var settings = await settingsService.GetAsync<MailSettings>();
        var culture = translations.ResolveCulture(user, httpContextAccessor.HttpContext);
        var userName = string.IsNullOrWhiteSpace(user.UserName) ? email : user.UserName;
        var mail = await ComposeAsync(kind, culture, settings, userName, link, lifetimeDays);

        if (!settings.IsSmtpConfigured)
        {
            logger.LogWarning(
                "Email not sent (no SMTP host is set). To: {To} Subject: {Subject} Link: {Link}",
                email, mail.Subject, link);
            return;
        }

        try
        {
            await DeliverAsync(settings, CreateMessage(settings, mail, email, userName), CancellationToken.None);
        }
        catch (Exception exception)
        {
            status.RecordFailed(ErrorText(exception));
            throw;
        }
        status.RecordSent();
        logger.LogInformation("Email {Kind} sent to user {UserId}", kind, user.Id);
    }

    private async Task<RenderedMail> ComposeAsync(
        string kind, string culture, MailSettings settings, string userName, string link, int lifetimeDays)
    {
        var branding = await settingsService.GetAsync<BrandingSettings>();
        var product = branding.ProductNameOr(settings.ProductName);
        var model = new EmailModel
        {
            Culture = culture,
            Kind = kind,
            ProductName = product,
            UserName = userName,
            Link = link,
            LifetimeDays = lifetimeDays,
            BrandColor = branding.PrimaryColor ?? EmailModel.DefaultBrandColor,
            LogoUrl = MailLogoUrl(branding),
        };
        var subject = translations.Get("mail", $"{kind}.subject", culture, product);
        var html = await RenderAsync(Templates[kind], model);
        // The sender name: the configured one when set, else the product name.
        var senderName = string.IsNullOrWhiteSpace(settings.FromName) ? product : settings.FromName;
        return new RenderedMail(subject, html, $"{subject}\n\n{link}\n", senderName);
    }

    /// <summary>
    /// The absolute URL of the logo for the mail header, or null (the product name is shown).
    /// SVG is left out: most mail clients don't show it.
    /// </summary>
    private string? MailLogoUrl(BrandingSettings branding)
        => branding.HasLogo && branding.LogoContentType != BrandingImages.Svg &&
           EndPoints.BrandingEndpoints.LogoPath(branding) is { } path && urls.TryGetBaseUrl() is { } baseUrl
            ? baseUrl + path
            : null;

    private static MimeMessage CreateMessage(MailSettings settings, RenderedMail mail, string to, string toName)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(mail.SenderName ?? settings.ProductName, settings.SenderAddress));
        message.To.Add(new MailboxAddress(toName, to));
        message.Subject = mail.Subject;
        message.Body = new BodyBuilder { HtmlBody = mail.Html, TextBody = mail.Text }.ToMessageBody();
        return message;
    }

    private static async Task DeliverAsync(MailSettings settings, MimeMessage message, CancellationToken cancellationToken)
    {
        using var client = new SmtpClient();
        var security = Enum.TryParse<SecureSocketOptions>(settings.SmtpSecurity, ignoreCase: true, out var parsed)
            ? parsed
            : SecureSocketOptions.Auto;
        await client.ConnectAsync(settings.SmtpHost!, settings.SmtpPort, security, cancellationToken);
        if (!string.IsNullOrEmpty(settings.SmtpUsername))
            await client.AuthenticateAsync(settings.SmtpUsername, settings.SmtpPassword ?? "", cancellationToken);
        await client.SendAsync(new MailKit.SendRequest(message), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }

    /// <summary>The error of a failed send, as shown to the admin (no stack trace).</summary>
    private static string ErrorText(Exception exception) => exception switch
    {
        SmtpCommandException smtp => $"SMTP {(int)smtp.StatusCode} {smtp.StatusCode}: {smtp.Message}",
        SmtpProtocolException protocol => $"SMTP protocol error: {protocol.Message}",
        AuthenticationException auth => $"Authentication failed: {auth.Message}",
        { InnerException: { } inner } when exception is not System.Net.Sockets.SocketException
            => $"{exception.Message} ({inner.Message})",
        _ => exception.Message,
    };

    private async Task<string> RenderAsync(Type template, EmailModel model)
    {
        await using var renderer = new HtmlRenderer(serviceProvider, loggerFactory);
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync(template,
                ParameterView.FromDictionary(new Dictionary<string, object?> { [nameof(EmailTemplateBase.Model)] = model }));
            return output.ToHtmlString();
        });
    }
}

/// <summary>A rendered mail: subject, HTML body and plain-text alternative.</summary>
public sealed record RenderedMail(string Subject, string Html, string Text, string? SenderName = null);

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

    public const string DefaultBrandColor = "#3b82f6";

    /// <summary>The primary colour (branding), "#rrggbb": buttons, links and the header line.</summary>
    public string BrandColor { get; init; } = DefaultBrandColor;

    /// <summary>The absolute URL of the logo (branding), or null to show the product name.</summary>
    public string? LogoUrl { get; init; }
}

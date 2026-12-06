using Identity.App.Email;

namespace Identity.App.Services.Settings;

/// <summary>
/// Mail sending, editable in the admin center. appsettings: the "Email" section
/// (<see cref="EmailSettings"/>). Without <see cref="SmtpHost"/> no mail is sent; the mail is
/// written to the log instead.
/// </summary>
public class MailSettings : ISettingsSection<MailSettings>
{
    public static string Key => "Mail";

    public string? SmtpHost { get; set; }
    public int SmtpPort { get; set; } = 587;
    public string? SmtpUsername { get; set; }

    [SecretSetting]
    public string? SmtpPassword { get; set; }

    /// <summary>MailKit SecureSocketOptions: Auto, None, SslOnConnect, StartTls or StartTlsWhenAvailable.</summary>
    public string SmtpSecurity { get; set; } = "Auto";

    /// <summary>Sender address. Defaults to the SMTP username, then no-reply@localhost.</summary>
    public string? From { get; set; }

    /// <summary>Sender name, also used as the product name in the texts. Defaults to "Identity".</summary>
    public string? FromName { get; set; }

    /// <summary>How long an invite link stays valid.</summary>
    public int InviteLifetimeDays { get; set; } = 7;

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsSmtpConfigured => !string.IsNullOrWhiteSpace(SmtpHost);

    public static MailSettings FromConfiguration(IConfiguration configuration)
    {
        var email = configuration.GetSection(EmailSettings.SectionName).Get<EmailSettings>() ?? new EmailSettings();
        return new MailSettings
        {
            SmtpHost = email.Smtp.Host,
            SmtpPort = email.Smtp.Port,
            SmtpUsername = email.Smtp.Username,
            SmtpPassword = email.Smtp.Password,
            SmtpSecurity = email.Smtp.Security,
            From = email.From,
            FromName = email.FromName,
            InviteLifetimeDays = email.InviteLifetimeDays,
        };
    }
}

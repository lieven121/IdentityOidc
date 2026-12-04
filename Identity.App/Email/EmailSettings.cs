namespace Identity.App.Email;

/// <summary>
/// The "Email" configuration section. Without Smtp:Host no mail is sent; the mail (including its
/// link) is written to the log instead, which is meant for development.
/// </summary>
public class EmailSettings
{
    public const string SectionName = "Email";

    public SmtpSettings Smtp { get; set; } = new();

    /// <summary>Sender address. Defaults to Smtp:Username, then no-reply@localhost.</summary>
    public string? From { get; set; }

    /// <summary>Sender name, also used as the product name in the texts. Defaults to "Identity".</summary>
    public string? FromName { get; set; }

    /// <summary>How long an invite link stays valid. Password reset and confirmation links last one day.</summary>
    public int InviteLifetimeDays { get; set; } = 7;

    public string ProductName => string.IsNullOrWhiteSpace(FromName) ? "Identity" : FromName;
}

public class SmtpSettings
{
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? Username { get; set; }
    public string? Password { get; set; }

    /// <summary>
    /// MailKit SecureSocketOptions: Auto (default), None, SslOnConnect, StartTls or
    /// StartTlsWhenAvailable.
    /// </summary>
    public string Security { get; set; } = "Auto";
}

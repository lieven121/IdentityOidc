namespace Identity.App.EndPoints.Admin.Models;

/// <summary>
/// The mail settings (admin center, Settings > Mail): the effective values, never the password.
/// </summary>
public class MailSettingsDto
{
    public string? SmtpHost { get; set; }
    public int SmtpPort { get; set; }
    public string? SmtpUsername { get; set; }

    /// <summary>Whether an SMTP password is set (saved or from appsettings). The password itself is write-only.</summary>
    public bool HasPassword { get; set; }

    /// <summary>MailKit SecureSocketOptions name: Auto, None, SslOnConnect, StartTls or StartTlsWhenAvailable.</summary>
    public required string SmtpSecurity { get; set; }

    public string? From { get; set; }
    public string? FromName { get; set; }
    public string? PublicUrl { get; set; }

    /// <summary>False: no SMTP host, mails are only written to the log.</summary>
    public bool IsSmtpConfigured { get; set; }

    /// <summary>The address the mails are sent from (From, else the username, else no-reply@localhost).</summary>
    public required string SenderAddress { get; set; }

    /// <summary>The base of the links in mails as used now (PublicUrl, else OpenIddict:Issuer); null when none.</summary>
    public string? EffectivePublicUrl { get; set; }

    /// <summary>The appsettings values (Email section, Hosting:PublicUrl).</summary>
    public required MailSettingsDefaultsDto Defaults { get; set; }

    /// <summary>The fields (camelCase names) saved in the admin center; the others come from appsettings.</summary>
    public required List<string> Overridden { get; set; }

    /// <summary>The mail kinds that can be previewed (settings/mail/preview/{template}).</summary>
    public required List<string> Templates { get; set; }

    /// <summary>The languages the mails are available in.</summary>
    public required List<string> Languages { get; set; }

    /// <summary>The last mail sent since the app started (UTC).</summary>
    public DateTime? LastSentAt { get; set; }

    /// <summary>The last failed send since the app started (UTC).</summary>
    public DateTime? LastFailedAt { get; set; }

    public string? LastError { get; set; }

    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
}

public class MailSettingsDefaultsDto
{
    public string? SmtpHost { get; set; }
    public int SmtpPort { get; set; }
    public string? SmtpUsername { get; set; }
    public bool HasPassword { get; set; }
    public required string SmtpSecurity { get; set; }
    public string? From { get; set; }
    public string? FromName { get; set; }
    public string? PublicUrl { get; set; }
}

/// <summary>Body of PUT settings/mail. A value equal to the appsettings value follows appsettings.</summary>
public class SaveMailSettingsDto
{
    public string? SmtpHost { get; set; }
    public int SmtpPort { get; set; } = 587;
    public string? SmtpUsername { get; set; }

    /// <summary>Null keeps the saved password, "" removes it (back to appsettings), anything else replaces it.</summary>
    public string? SmtpPassword { get; set; }

    public string SmtpSecurity { get; set; } = "Auto";
    public string? From { get; set; }
    public string? FromName { get; set; }
    public string? PublicUrl { get; set; }
}

/// <summary>Body of POST settings/mail/test.</summary>
public class SendTestMailDto
{
    public required string To { get; set; }

    /// <summary>Test these (unsaved) settings instead of the saved ones. A null password uses the saved one.</summary>
    public SaveMailSettingsDto? Settings { get; set; }
}

public class TestMailResultDto
{
    public bool Success { get; set; }

    /// <summary>The SMTP or connection error when the mail could not be sent.</summary>
    public string? Error { get; set; }
}

public class MailPreviewDto
{
    public required string Template { get; set; }
    public required string Language { get; set; }
    public required string Subject { get; set; }

    /// <summary>The complete HTML document; show it in a sandboxed iframe (srcdoc).</summary>
    public required string Html { get; set; }
}

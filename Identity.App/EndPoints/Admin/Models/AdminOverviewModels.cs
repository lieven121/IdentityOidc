namespace Identity.App.EndPoints.Admin.Models;

/// <summary>The admin center dashboard (GET overview).</summary>
public class AdminOverviewDto
{
    public required UserCountsDto Users { get; set; }

    /// <summary>The last 7 days (UTC), oldest first, today included.</summary>
    public List<SignInDayDto> SignIns { get; set; } = [];

    /// <summary>The IP addresses with the most failed sign-ins in the last 7 days.</summary>
    public List<FailingIpDto> TopFailingIps { get; set; } = [];

    public int Applications { get; set; }

    public List<CertificateInfoDto> Certificates { get; set; } = [];

    public required MailStatusDto Mail { get; set; }

    /// <summary>The latest admin actions (audit log, Admin category).</summary>
    public List<AuditLogEntryDto> RecentAdminActivity { get; set; } = [];
}

/// <summary>User counts; each matches the users list with the same status filter (UserStatusFilter).</summary>
public class UserCountsDto
{
    public int Total { get; set; }
    public int Active { get; set; }
    public int Deactivated { get; set; }
    public int Locked { get; set; }
    public int WithoutMfa { get; set; }
    public int Unconfirmed { get; set; }
    public int PendingInvites { get; set; }

    /// <summary>Members of the Admin role without an authenticator app or passkey (not deactivated).</summary>
    public int AdminsWithoutMfa { get; set; }
}

public class SignInDayDto
{
    /// <summary>The day (UTC midnight).</summary>
    public DateTime Date { get; set; }
    public int Succeeded { get; set; }
    public int Failed { get; set; }
}

public class FailingIpDto
{
    public required string IpAddress { get; set; }
    public int Failures { get; set; }
    public DateTime LastAt { get; set; }
}

/// <summary>A signing or encryption credential of the OpenID Connect server.</summary>
public class CertificateInfoDto
{
    /// <summary>signing or encryption.</summary>
    public required string Usage { get; set; }

    /// <summary>The certificate subject, or the key type for a key that isn't a certificate.</summary>
    public string? Subject { get; set; }

    public string? Thumbprint { get; set; }

    /// <summary>Expiry (UTC); null for a key without a certificate (it doesn't expire).</summary>
    public DateTime? NotAfter { get; set; }
}

public class MailStatusDto
{
    /// <summary>An SMTP server is set; without one mails are only written to the log.</summary>
    public bool SmtpConfigured { get; set; }
    public DateTime? LastSentAt { get; set; }
    public DateTime? LastFailedAt { get; set; }
    public string? LastError { get; set; }
    public bool LastAttemptFailed { get; set; }
}

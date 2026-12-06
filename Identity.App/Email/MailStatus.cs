namespace Identity.App.Email;

/// <summary>
/// The outcome of the last mails sent since the app started (in memory), for the admin center
/// (mail settings, overview). Whether SMTP is configured comes from MailSettings.IsSmtpConfigured.
/// </summary>
[RegisterSingleton]
public class MailStatus
{
    private readonly Lock _lock = new();

    /// <summary>UTC time of the last mail handed to the SMTP server.</summary>
    public DateTime? LastSentAt { get; private set; }

    /// <summary>UTC time of the last failed send.</summary>
    public DateTime? LastFailedAt { get; private set; }

    /// <summary>The error of the last failed send.</summary>
    public string? LastError { get; private set; }

    /// <summary>True when the last attempt failed.</summary>
    public bool LastAttemptFailed
    {
        get
        {
            lock (_lock)
                return LastFailedAt != null && (LastSentAt == null || LastFailedAt > LastSentAt);
        }
    }

    public void RecordSent()
    {
        lock (_lock)
            LastSentAt = DateTime.UtcNow;
    }

    public void RecordFailed(string error)
    {
        lock (_lock)
        {
            LastFailedAt = DateTime.UtcNow;
            LastError = error.Length <= 1000 ? error : error[..1000];
        }
    }
}

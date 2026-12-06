namespace Identity.App.Services.Settings;

/// <summary>
/// Audit log retention and the app log buffer. appsettings: the "AdminLogs" section.
/// </summary>
public class LogSettings : ISettingsSection<LogSettings>
{
    public const string SectionName = "AdminLogs";
    public const int DefaultRetentionDays = 90;
    public const int MaxRetentionDays = 3650;
    public const int DefaultAppLogCapacity = 2000;

    public static string Key => "Logs";

    /// <summary>Audit log entries older than this are deleted (daily).</summary>
    public int RetentionDays { get; set; } = DefaultRetentionDays;

    /// <summary>The lowest level kept in the in-memory app log (admin center, App logs).</summary>
    public LogLevel AppLogMinimumLevel { get; set; } = LogLevel.Warning;

    public static LogSettings FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        return new LogSettings
        {
            RetentionDays = section.GetValue<int?>(nameof(RetentionDays)) ?? DefaultRetentionDays,
            AppLogMinimumLevel = section.GetValue<LogLevel?>(nameof(AppLogMinimumLevel)) ?? LogLevel.Warning,
        };
    }
}

using System.ComponentModel.DataAnnotations;

namespace Identity.App.Data;

/// <summary>
/// One settings section edited in the admin center (Services/SettingsService), stored as JSON.
/// Only the values set in the UI are stored; everything else comes from appsettings.
/// </summary>
public class Setting
{
    /// <summary>The section key, e.g. "Mail" or "Logs".</summary>
    [MaxLength(100)]
    public string Key { get; set; } = null!;

    /// <summary>JSON object with the overridden values; secret fields are encrypted (IDataProtector).</summary>
    public string Value { get; set; } = "{}";

    /// <summary>True when <see cref="Value"/> contains at least one encrypted secret.</summary>
    public bool IsSecret { get; set; }

    /// <summary>UTC.</summary>
    public DateTime UpdatedAt { get; set; }

    /// <summary>The user id (or client id) that saved the section last.</summary>
    [MaxLength(450)]
    public string? UpdatedBy { get; set; }
}

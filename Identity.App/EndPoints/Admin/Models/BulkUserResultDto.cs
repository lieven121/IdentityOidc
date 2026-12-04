namespace Identity.App.EndPoints.Admin.Models;

/// <summary>The outcome of a bulk action for one user.</summary>
public class BulkUserResultDto
{
    public required string UserId { get; set; }
    public bool Succeeded { get; set; }

    /// <summary>
    /// Why it failed, as a stable code: user-not-found, role-not-found, config-managed,
    /// own-admin-role, own-account, deactivated, mail-failed, failed. Null when it succeeded.
    /// </summary>
    public string? Error { get; set; }
}

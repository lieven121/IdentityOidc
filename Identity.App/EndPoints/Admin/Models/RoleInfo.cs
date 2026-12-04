namespace Identity.App.EndPoints.Admin.Models;

public class RoleInfo
{
    public required string Id { get; set; }
    public required string Name { get; set; }
    public int UserCount { get; set; }

    /// <summary>
    /// Declared in OpenIddict:Roles (or Admin); can't be renamed or deleted.
    /// </summary>
    public bool IsConfigManaged { get; set; }

    /// <summary>Members must use two-factor authentication (configuration or the admin toggle).</summary>
    public bool RequiresTwoFactor { get; set; }

    /// <summary>
    /// 2FA is required by OpenIddict:EnforceTwoFactorRoles, so the admin toggle can't turn it off.
    /// </summary>
    public bool TwoFactorConfigManaged { get; set; }
}

using Identity.App.Services.Settings;

namespace Identity.App.EndPoints.Admin.Models;

/// <summary>The security policy values (see Services/Settings/SecurityPolicySettings).</summary>
public class SecurityPolicyValuesDto
{
    public bool EnforceTwoFactor { get; set; }
    public int PasswordRequiredLength { get; set; }
    public bool PasswordRequireDigit { get; set; }
    public bool PasswordRequireLowercase { get; set; }
    public bool PasswordRequireUppercase { get; set; }
    public bool PasswordRequireNonAlphanumeric { get; set; }
    public int PasswordRequiredUniqueChars { get; set; }
    public int LockoutMaxFailedAttempts { get; set; }
    public int LockoutMinutes { get; set; }
    public int AccessTokenLifetimeMinutes { get; set; }
    public int IdentityTokenLifetimeMinutes { get; set; }
    public int RefreshTokenLifetimeDays { get; set; }
    public int InviteLifetimeDays { get; set; }

    public static SecurityPolicyValuesDto From(SecurityPolicySettings s) => new()
    {
        EnforceTwoFactor = s.EnforceTwoFactor,
        PasswordRequiredLength = s.PasswordRequiredLength,
        PasswordRequireDigit = s.PasswordRequireDigit,
        PasswordRequireLowercase = s.PasswordRequireLowercase,
        PasswordRequireUppercase = s.PasswordRequireUppercase,
        PasswordRequireNonAlphanumeric = s.PasswordRequireNonAlphanumeric,
        PasswordRequiredUniqueChars = s.PasswordRequiredUniqueChars,
        LockoutMaxFailedAttempts = s.LockoutMaxFailedAttempts,
        LockoutMinutes = s.LockoutMinutes,
        AccessTokenLifetimeMinutes = s.AccessTokenLifetimeMinutes,
        IdentityTokenLifetimeMinutes = s.IdentityTokenLifetimeMinutes,
        RefreshTokenLifetimeDays = s.RefreshTokenLifetimeDays,
        InviteLifetimeDays = s.InviteLifetimeDays,
    };

    public SecurityPolicySettings ToSettings() => new()
    {
        EnforceTwoFactor = EnforceTwoFactor,
        PasswordRequiredLength = PasswordRequiredLength,
        PasswordRequireDigit = PasswordRequireDigit,
        PasswordRequireLowercase = PasswordRequireLowercase,
        PasswordRequireUppercase = PasswordRequireUppercase,
        PasswordRequireNonAlphanumeric = PasswordRequireNonAlphanumeric,
        PasswordRequiredUniqueChars = PasswordRequiredUniqueChars,
        LockoutMaxFailedAttempts = LockoutMaxFailedAttempts,
        LockoutMinutes = LockoutMinutes,
        AccessTokenLifetimeMinutes = AccessTokenLifetimeMinutes,
        IdentityTokenLifetimeMinutes = IdentityTokenLifetimeMinutes,
        RefreshTokenLifetimeDays = RefreshTokenLifetimeDays,
        InviteLifetimeDays = InviteLifetimeDays,
    };
}

/// <summary>The security policies (admin center, Protection > Security policies).</summary>
public class SecurityPoliciesDto
{
    /// <summary>The values in force.</summary>
    public required SecurityPolicyValuesDto Values { get; set; }

    /// <summary>The appsettings values (SecurityPolicies section, OpenIddict:EnforceTwoFactor, Email:InviteLifetimeDays).</summary>
    public required SecurityPolicyValuesDto Defaults { get; set; }

    /// <summary>The fields (camelCase names) saved in the admin center.</summary>
    public required List<string> Overridden { get; set; }

    /// <summary>Roles whose members must use MFA from appsettings (OpenIddict:EnforceTwoFactorRoles); read-only here.</summary>
    public required List<string> ConfigTwoFactorRoles { get; set; }

    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
}

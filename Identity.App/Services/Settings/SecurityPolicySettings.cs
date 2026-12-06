using Identity.App.Email;

namespace Identity.App.Services.Settings;

/// <summary>
/// Security policies, editable in the admin center (Protection > Security policies) and applied
/// without a restart: global MFA (Services/TwoFactorPolicy), password and lockout rules
/// (Hosting/IdentityConfig, SecurityPolicyIdentityOptions), token lifetimes (the OIDC token
/// endpoint) and the invite link lifetime (Email/InviteTokenProvider).
/// appsettings: the "SecurityPolicies" section; EnforceTwoFactor defaults to
/// OpenIddict:EnforceTwoFactor and InviteLifetimeDays to Email:InviteLifetimeDays.
/// </summary>
public class SecurityPolicySettings : ISettingsSection<SecurityPolicySettings>
{
    public const string SectionName = "SecurityPolicies";

    public static string Key => "SecurityPolicies";

    /// <summary>Every user must use MFA (TOTP or a passkey). Role-based enforcement comes on top.</summary>
    public bool EnforceTwoFactor { get; set; }

    public int PasswordRequiredLength { get; set; } = 8;
    public bool PasswordRequireDigit { get; set; } = true;
    public bool PasswordRequireLowercase { get; set; } = true;
    public bool PasswordRequireUppercase { get; set; } = true;
    public bool PasswordRequireNonAlphanumeric { get; set; }
    public int PasswordRequiredUniqueChars { get; set; } = 1;

    /// <summary>Failed sign-ins before the account is locked out.</summary>
    public int LockoutMaxFailedAttempts { get; set; } = 5;

    public int LockoutMinutes { get; set; } = 15;

    public int AccessTokenLifetimeMinutes { get; set; } = 60;
    public int IdentityTokenLifetimeMinutes { get; set; } = 20;
    public int RefreshTokenLifetimeDays { get; set; } = 14;

    /// <summary>How long an invite link stays valid.</summary>
    public int InviteLifetimeDays { get; set; } = 7;

    // Allowed ranges, checked by the admin API.
    public const int MinPasswordLength = 6;
    public const int MaxPasswordLength = 128;
    public const int MaxLockoutAttempts = 100;
    public const int MaxLockoutMinutes = 1440 * 30;
    public const int MinTokenMinutes = 1;
    public const int MaxAccessTokenMinutes = 1440;
    public const int MaxIdentityTokenMinutes = 1440;
    public const int MaxRefreshTokenDays = 365;
    public const int MaxInviteDays = 90;

    public static SecurityPolicySettings FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        var defaults = new SecurityPolicySettings();
        section.Bind(defaults);
        defaults.EnforceTwoFactor = section.GetValue<bool?>(nameof(EnforceTwoFactor))
            ?? configuration.GetValue<bool>("OpenIddict:EnforceTwoFactor");
        defaults.InviteLifetimeDays = section.GetValue<int?>(nameof(InviteLifetimeDays))
            ?? configuration.GetValue<int?>($"{EmailSettings.SectionName}:{nameof(EmailSettings.InviteLifetimeDays)}")
            ?? 7;
        return defaults;
    }
}

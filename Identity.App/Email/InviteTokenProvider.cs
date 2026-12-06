using Identity.App.Services;
using Identity.App.Services.Settings;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

namespace Identity.App.Email;

/// <summary>
/// Data-protection tokens for invite links, with their own lifetime (SecurityPolicySettings,
/// admin center, default Email:InviteLifetimeDays) instead of the one day of password reset tokens.
/// Like those, a token stops working once the security stamp changes, i.e. after the invite was
/// accepted. Token providers are transient (one per UserManager, so per request): the lifetime is
/// read from the current settings each time, and a change applies to existing links as well.
/// </summary>
public class InviteTokenProvider<TUser>(
    IDataProtectionProvider dataProtectionProvider,
    SettingsService settings,
    ILogger<DataProtectorTokenProvider<TUser>> logger)
    : DataProtectorTokenProvider<TUser>(
        dataProtectionProvider,
        Microsoft.Extensions.Options.Options.Create(InviteTokenProviderOptions.FromSettings(settings)),
        logger)
    where TUser : class
{
    public const string ProviderName = "Invite";
    public const string Purpose = "Invite";
}

public class InviteTokenProviderOptions : DataProtectionTokenProviderOptions
{
    public InviteTokenProviderOptions()
    {
        Name = "InviteDataProtectorTokenProvider";
        TokenLifespan = TimeSpan.FromDays(7);
    }

    public static InviteTokenProviderOptions FromSettings(SettingsService settings) => new()
    {
        TokenLifespan = TimeSpan.FromDays(Math.Max(settings.Get<SecurityPolicySettings>().InviteLifetimeDays, 1)),
    };
}

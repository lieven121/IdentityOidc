using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Identity.App.Email;

/// <summary>
/// Data-protection tokens for invite links, with their own lifetime (Email:InviteLifetimeDays)
/// instead of the one day of password reset tokens. Like those, a token stops working once the
/// security stamp changes, i.e. after the invite was accepted.
/// </summary>
public class InviteTokenProvider<TUser>(
    IDataProtectionProvider dataProtectionProvider,
    IOptions<InviteTokenProviderOptions> options,
    ILogger<DataProtectorTokenProvider<TUser>> logger)
    : DataProtectorTokenProvider<TUser>(dataProtectionProvider, options, logger)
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
}

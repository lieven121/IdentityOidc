using Identity.App.Data;
using Identity.App.Services.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Identity.App.Services;

/// <summary>
/// Decides whether a user must use multi-factor authentication and whether they already do.
/// Required: the global setting (SecurityPolicySettings.EnforceTwoFactor, admin center, default
/// OpenIddict:EnforceTwoFactor), membership of a role in OpenIddict:EnforceTwoFactorRoles,
/// or membership of a role with the <see cref="RequireTwoFactorClaim"/> role claim (set in the admin UI).
/// Satisfied: TOTP enabled, or at least one registered passkey.
/// </summary>
[RegisterScoped]
public class TwoFactorPolicy(
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext dbContext,
    ConfigEntries configEntries,
    SettingsService settings)
{
    /// <summary>Role claim type that makes members of the role require 2FA (value "true").</summary>
    public const string RequireTwoFactorClaim = "identity:require_2fa";

    public async Task<bool> IsRequiredAsync(ApplicationUser user)
    {
        if ((await settings.GetAsync<SecurityPolicySettings>()).EnforceTwoFactor)
            return true;

        var roles = await userManager.GetRolesAsync(user);
        if (roles.Count == 0)
            return false;

        if (roles.Any(IsConfigRequired))
            return true;

        return (await GetClaimRequiredRolesAsync()).Overlaps(roles);
    }

    /// <summary>Whether members of the role must use 2FA (configuration or role claim).</summary>
    public async Task<bool> IsRoleRequiredAsync(string roleName)
        => IsConfigRequired(roleName) || (await GetClaimRequiredRolesAsync()).Contains(roleName);

    /// <summary>The role is listed in OpenIddict:EnforceTwoFactorRoles.</summary>
    public bool IsConfigRequired(string? roleName)
        => !string.IsNullOrEmpty(roleName) &&
           configEntries.EnforceTwoFactorRoles.Contains(roleName, StringComparer.OrdinalIgnoreCase);

    /// <summary>Names of the roles that carry the <see cref="RequireTwoFactorClaim"/> claim.</summary>
    public async Task<HashSet<string>> GetClaimRequiredRolesAsync()
    {
        var names = await dbContext.RoleClaims
            .Where(c => c.ClaimType == RequireTwoFactorClaim && c.ClaimValue == "true")
            .Join(dbContext.Roles, c => c.RoleId, r => r.Id, (c, r) => r.Name)
            .ToListAsync();
        return names.Where(n => n != null).Cast<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public async Task<bool> IsSatisfiedAsync(ApplicationUser user)
    {
        if (user.TwoFactorEnabled)
            return true;

        return (await userManager.GetPasskeysAsync(user)).Count > 0;
    }

    public async Task<bool> NeedsSetupAsync(ApplicationUser user)
        => await IsRequiredAsync(user) && !await IsSatisfiedAsync(user);
}

public static class TwoFactorPolicyExtensions
{
    /// <summary>
    /// Fails authorization while the signed-in user still has to set up 2FA.
    /// </summary>
    public static AuthorizationPolicyBuilder RequireTwoFactorCompliance(this AuthorizationPolicyBuilder policy)
        => policy.RequireAssertion(async context =>
        {
            if (context.Resource is not HttpContext httpContext)
                return false;

            var services = httpContext.RequestServices;
            var user = await services.GetRequiredService<UserManager<ApplicationUser>>().GetUserAsync(context.User);
            return user != null && !await services.GetRequiredService<TwoFactorPolicy>().NeedsSetupAsync(user);
        });
}

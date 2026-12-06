using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Identity.App.Services.Settings;

/// <summary>
/// The <see cref="IOptions{IdentityOptions}"/> of the app (registered in Hosting/IdentityConfig,
/// replacing the default that caches the value for the app's lifetime): the configured options
/// with the password and lockout rules of <see cref="SecurityPolicySettings"/> on top, read on
/// every access. UserManager and SignInManager are scoped and read the options in their
/// constructor, so a saved policy applies from the next request on, without a restart.
/// </summary>
/// <remarks>
/// Reading the settings can create the first ApplicationDbContext, whose model building reads
/// IdentityOptions (Stores) again; that nested read gets the configured options without the
/// policies, which don't affect the model.
/// </remarks>
public sealed class SecurityPolicyIdentityOptions(IOptionsMonitor<IdentityOptions> monitor, SettingsService settings)
    : IOptions<IdentityOptions>
{
    private static readonly AsyncLocal<bool> Reading = new();

    public IdentityOptions Value
    {
        get
        {
            var configured = monitor.CurrentValue;
            if (Reading.Value)
                return configured;

            SecurityPolicySettings policies;
            Reading.Value = true;
            try
            {
                policies = settings.Get<SecurityPolicySettings>();
            }
            finally
            {
                Reading.Value = false;
            }

            // A shallow copy (the other option groups are shared with the configured value), with
            // new Password and Lockout groups.
            var options = new IdentityOptions();
            foreach (var property in OptionGroups)
                property.SetValue(options, property.GetValue(configured));

            options.Password = new PasswordOptions
            {
                RequiredLength = policies.PasswordRequiredLength,
                RequireDigit = policies.PasswordRequireDigit,
                RequireLowercase = policies.PasswordRequireLowercase,
                RequireUppercase = policies.PasswordRequireUppercase,
                RequireNonAlphanumeric = policies.PasswordRequireNonAlphanumeric,
                RequiredUniqueChars = policies.PasswordRequiredUniqueChars,
            };
            options.Lockout = new LockoutOptions
            {
                AllowedForNewUsers = configured.Lockout.AllowedForNewUsers,
                MaxFailedAccessAttempts = policies.LockoutMaxFailedAttempts,
                DefaultLockoutTimeSpan = TimeSpan.FromMinutes(policies.LockoutMinutes),
            };
            return options;
        }
    }

    private static readonly System.Reflection.PropertyInfo[] OptionGroups = typeof(IdentityOptions)
        .GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
        .Where(p => p is { CanRead: true, CanWrite: true })
        .ToArray();
}

using Microsoft.AspNetCore.Identity;
using OpenIddict.Abstractions;
using Identity.App.Data;
using Identity.App.Email;
using Identity.App.Services.Settings;
using Microsoft.Extensions.Options;
using OpenIddict.Client.AspNetCore;

namespace Identity.App.Hosting;
public static class IdentityConfig
{
    public static IHostApplicationBuilder ConfigureIdentity(this IHostApplicationBuilder app)
    {

        app.Services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.SignIn.RequireConfirmedAccount = true;
                options.SignIn.RequireConfirmedEmail = true;
                options.SignIn.RequireConfirmedPhoneNumber = false;

                // Password and lockout rules: SecurityPolicySettings (admin center), applied by
                // SecurityPolicyIdentityOptions below.
                options.Lockout.AllowedForNewUsers = true;

                options.User.RequireUniqueEmail = true;

                // Version3 adds the AspNetUserPasskeys table.
                options.Stores.SchemaVersion = IdentitySchemaVersions.Version3;

            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddSignInManager<Identity.App.Services.AppSignInManager>()
            .AddDefaultTokenProviders()
            .AddTokenProvider<InviteTokenProvider<ApplicationUser>>(InviteTokenProvider<ApplicationUser>.ProviderName);

        app.Services.Configure<IdentityOptions>(options =>
        {
            options.ClaimsIdentity.UserNameClaimType = OpenIddictConstants.Claims.Email;
            //options.ClaimsIdentity.UserNameClaimType = OpenIddictConstants.Claims.Name;
            options.ClaimsIdentity.UserIdClaimType = OpenIddictConstants.Claims.Subject;
            options.ClaimsIdentity.RoleClaimType = OpenIddictConstants.Claims.Role;
        }); 

        // The security policies change at runtime: IOptions<IdentityOptions> (read by the scoped
        // UserManager and SignInManager) applies the current password and lockout rules.
        app.Services.AddSingleton<IOptions<IdentityOptions>, SecurityPolicyIdentityOptions>();

        // ServerDomain defaults to the request host; set Passkeys:ServerDomain to pin the relying party.
        app.Services.Configure<IdentityPasskeyOptions>(app.Configuration.GetSection("Passkeys"));

        app.Services.AddAuthentication(options =>
        {
            options.DefaultScheme = IdentityConstants.ApplicationScheme;
            options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
        })
        .AddIdentityCookies(options =>
        {
            options?.ApplicationCookie?.Configure(c =>
            {
                c.LoginPath = "/Login";
                //c.
            });
        });


        // One policy per External API permission scope.
        app.Services.AddAuthorization(Identity.App.EndPoints.External.ExternalEndpoints.AddPolicies);


        return app;
    }

    public static IApplicationBuilder UseIdentity(this WebApplication app)
    {
        app.UseCors();

        return app;
    }
}

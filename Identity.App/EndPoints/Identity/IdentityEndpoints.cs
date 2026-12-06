using Humanizer;
using Identity.App.Data;
using Identity.App.Email;
using Identity.App.EndPoints.Identity.Models;
using Identity.App.Hosting;
using Identity.App.Services;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;
using OpenIddict.Abstractions;

namespace Identity.App.EndPoints.Identity;

public static class IdentityEndpoints
{
    public static IEndpointRouteBuilder MapIdentityEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("");

        group
            .WithTags("Identity")
            .WithName("Identity");

        group.MapPost("/login", LoginHandler)
            .WithName("Login")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitingConfig.LoginPolicy);

        group.MapPost("/passkey/request-options", PasskeyRequestOptionsHandler)
            .WithName("PasskeyRequestOptions")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitingConfig.LoginPolicy);

        group.MapPost("/passkey/login", PasskeyLoginHandler)
            .WithName("PasskeyLogin")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitingConfig.LoginPolicy);

        // Account recovery: anonymous, rate limited like the login, audit-logged.
        group.MapPost("/forgot-password", ForgotPasswordHandler)
            .WithName("ForgotPassword")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitingConfig.LoginPolicy);

        group.MapPost("/reset-password", ResetPasswordHandler)
            .WithName("ResetPasswordWithCode")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitingConfig.LoginPolicy);

        group.MapPost("/accept-invite", AcceptInviteHandler)
            .WithName("AcceptInvite")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitingConfig.LoginPolicy);

        group.MapPost("/confirm-email", ConfirmEmailHandler)
            .WithName("ConfirmEmail")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitingConfig.LoginPolicy);

        // The display name and home address of an application, for the access denied page.
        group.MapGet("/application-info/{clientId}", ApplicationInfoHandler)
            .WithName("ApplicationInfo")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitingConfig.LoginPolicy);

        // The password rules (security policies, admin center), for the password forms.
        group.MapGet("/password-policy", PasswordPolicyHandler)
            .WithName("PasswordPolicy")
            .AllowAnonymous();

        group.MapPost("/logout", LogoutHandler)
            .WithName("Logout")
            .RequireAuthorization();


        #region Handlers

        static async Task<Ok<PasswordPolicyDto>> PasswordPolicyHandler(SettingsService settings)
        {
            var policies = await settings.GetAsync<Services.Settings.SecurityPolicySettings>();
            return TypedResults.Ok(new PasswordPolicyDto
            {
                RequiredLength = policies.PasswordRequiredLength,
                RequireDigit = policies.PasswordRequireDigit,
                RequireLowercase = policies.PasswordRequireLowercase,
                RequireUppercase = policies.PasswordRequireUppercase,
                RequireNonAlphanumeric = policies.PasswordRequireNonAlphanumeric,
                RequiredUniqueChars = policies.PasswordRequiredUniqueChars,
            });
        }


        async Task<IResult> LoginHandler(
                       LoginRequest dto,

                       SignInManager<ApplicationUser> signInManager,
                       UserManager<ApplicationUser> userManager,
                       ServerTranslations translations,
                       SecurityAudit audit,
                       HttpContext httpContext)
        {
            var user = await userManager.FindByEmailAsync(dto.Email);

            var isPersistent = true;

            if (string.IsNullOrWhiteSpace(user?.UserName))
            {
                audit.Log(SecurityEvent.LoginFailed, success: false, detail: $"unknown email '{dto.Email}'");
                await Task.Delay(Random.Shared.Next(100, 500));
                return Results.Unauthorized();
            }

            var result = await signInManager.PasswordSignInAsync(user.UserName, dto.Password, isPersistent, lockoutOnFailure: true);

            if (result.RequiresTwoFactor)
            {
                var codeSupplied = true;
                if (!string.IsNullOrEmpty(dto.TwoFactorCode))
                {
                    result = await signInManager.TwoFactorAuthenticatorSignInAsync(dto.TwoFactorCode, isPersistent, rememberClient: isPersistent);
                }
                else if (!string.IsNullOrEmpty(dto.TwoFactorRecoveryCode))
                {
                    result = await signInManager.TwoFactorRecoveryCodeSignInAsync(dto.TwoFactorRecoveryCode);
                }
                else
                {
                    codeSupplied = false;
                }

                if (result.IsLockedOut)
                {
                    audit.Log(SecurityEvent.LoginLockedOut, success: false, userId: user.Id);
                    return Results.Unauthorized();
                }
                if (!result.Succeeded)
                {
                    if (codeSupplied)
                        audit.Log(SecurityEvent.LoginTwoFactorFailed, success: false, userId: user.Id);
                    return Results.Accepted("Otp Required");
                }
            }

            //var user = await userManager.FindByEmailAsync("admin@localhost");

            //await signInManager.SignInAsync(user, true);
            if (!result.Succeeded)
            {
                // Deactivation is checked before the password, so only say so once the password
                // is proven; a wrong one counts towards lockout like any failed sign-in.
                if (result.IsNotAllowed && user.DeactivatedAt != null)
                    return await DeactivatedLoginAsync(user, dto.Password, userManager, audit);

                // A locked out account gets the generic answer: telling it apart before the
                // password is checked would reveal which addresses have an account, and checking
                // the password during the lockout would let it be guessed anyway.
                if (result.IsLockedOut)
                    audit.Log(SecurityEvent.LoginLockedOut, success: false, userId: user.Id);
                else
                    audit.Log(SecurityEvent.LoginFailed, success: false, userId: user.Id,
                        detail: !result.IsNotAllowed ? "invalid password" : "sign-in not allowed (unconfirmed account)");
                return Results.Unauthorized();
            }

            audit.Log(SecurityEvent.LoginSucceeded, userId: user.Id);
            await SetLanguageIfEmptyAsync(user, userManager, translations, httpContext);
            return Results.Ok("Logged In");
        }

        async Task<IResult> DeactivatedLoginAsync(
            ApplicationUser user,
            string password,
            UserManager<ApplicationUser> userManager,
            SecurityAudit audit)
        {
            if (await userManager.IsLockedOutAsync(user))
            {
                audit.Log(SecurityEvent.LoginLockedOut, success: false, userId: user.Id, detail: "deactivated");
                return Results.Unauthorized();
            }
            if (!await userManager.CheckPasswordAsync(user, password))
            {
                await userManager.AccessFailedAsync(user);
                audit.Log(SecurityEvent.LoginFailed, success: false, userId: user.Id, detail: "invalid password (deactivated)");
                return Results.Unauthorized();
            }

            await userManager.ResetAccessFailedCountAsync(user);
            audit.Log(SecurityEvent.LoginFailed, success: false, userId: user.Id, detail: "sign-in not allowed (deactivated)");
            return LoginRefused(AccountErrors.Deactivated);
        }

        // Usernameless: no user is passed, so the browser offers any discoverable passkey for this site.
        async Task<Ok<PasskeyOptionsDto>> PasskeyRequestOptionsHandler(SignInManager<ApplicationUser> signInManager)
        {
            var optionsJson = await signInManager.MakePasskeyRequestOptionsAsync(null);
            return TypedResults.Ok(new PasskeyOptionsDto { OptionsJson = optionsJson });
        }

        // A passkey is device possession plus biometric/PIN, so it counts as MFA and skips the OTP step.
        // Mirrors SignInManager.PasskeySignInAsync, but signs in persistently like the password login.
        async Task<Results<Ok<string>, UnauthorizedHttpResult, JsonHttpResult<AccountErrorDto>>> PasskeyLoginHandler(
            PasskeyCredentialDto dto,
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager,
            ServerTranslations translations,
            SecurityAudit audit,
            HttpContext httpContext)
        {
            PasskeyAssertionResult<ApplicationUser> assertion;
            try
            {
                assertion = await signInManager.PerformPasskeyAssertionAsync(dto.CredentialJson);
            }
            catch (InvalidOperationException)
            {
                // No (or expired) assertion state cookie.
                audit.Log(SecurityEvent.LoginFailed, success: false, detail: "passkey: no sign-in in progress");
                return TypedResults.Unauthorized();
            }
            if (!assertion.Succeeded)
            {
                audit.Log(SecurityEvent.LoginFailed, success: false, detail: $"passkey: {assertion.Failure.Message}");
                return TypedResults.Unauthorized();
            }

            // The passkey proves who this is, so the reason can be told.
            var user = assertion.User;
            if (user.DeactivatedAt != null)
            {
                audit.Log(SecurityEvent.LoginFailed, success: false, userId: user.Id, detail: "passkey: deactivated");
                return LoginRefused(AccountErrors.Deactivated);
            }
            if (await userManager.IsLockedOutAsync(user))
            {
                audit.Log(SecurityEvent.LoginLockedOut, success: false, userId: user.Id, detail: "passkey");
                return LoginRefused(AccountErrors.LockedOut);
            }
            if (!await signInManager.CanSignInAsync(user))
            {
                audit.Log(SecurityEvent.LoginFailed, success: false, userId: user.Id, detail: "passkey: sign-in not allowed");
                return TypedResults.Unauthorized();
            }

            // Stores the new signature counter and backup state.
            var updateResult = await userManager.AddOrUpdatePasskeyAsync(user, assertion.Passkey);
            if (!updateResult.Succeeded)
            {
                audit.Log(SecurityEvent.LoginFailed, success: false, userId: user.Id,
                    detail: $"passkey: {string.Join(", ", updateResult.Errors.Select(e => e.Code))}");
                return TypedResults.Unauthorized();
            }

            await signInManager.SignInAsync(user, isPersistent: true, authenticationMethod: "passkey");
            audit.Log(SecurityEvent.LoginSucceeded, userId: user.Id, detail: "passkey");
            await SetLanguageIfEmptyAsync(user, userManager, translations, httpContext);
            return TypedResults.Ok("Logged In");
        }

        // A user without a language gets the browser's on their first sign-in (used for mails).
        async Task SetLanguageIfEmptyAsync(
            ApplicationUser user,
            UserManager<ApplicationUser> userManager,
            ServerTranslations translations,
            HttpContext httpContext)
        {
            if (!string.IsNullOrEmpty(user.Language))
                return;
            var language = translations.ResolveRequestLanguage(httpContext);
            if (language is null)
                return;
            user.Language = language;
            await userManager.UpdateAsync(user);
        }

        // Always 200, so it can't be used to find out which addresses have an account.
        async Task<Ok> ForgotPasswordHandler(
            ForgotPasswordDto dto,
            UserManager<ApplicationUser> userManager,
            AccountMailer mailer,
            SecurityAudit audit)
        {
            var user = string.IsNullOrWhiteSpace(dto.Email) ? null : await userManager.FindByEmailAsync(dto.Email.Trim());
            if (user == null || user.DeactivatedAt != null)
            {
                audit.Log(SecurityEvent.PasswordResetRequested, success: false, userId: user?.Id,
                    detail: user == null ? "unknown email" : "deactivated");
                await Task.Delay(Random.Shared.Next(100, 500));
                return TypedResults.Ok();
            }

            audit.Log(SecurityEvent.PasswordResetRequested, userId: user.Id);
            await mailer.SendPasswordResetLinkAsync(user);
            return TypedResults.Ok();
        }

        async Task<Results<Ok, BadRequest<AccountErrorDto>>> ResetPasswordHandler(
            SetPasswordWithCodeDto dto,
            UserManager<ApplicationUser> userManager,
            SecurityAudit audit)
        {
            var (user, token) = await FindLinkUserAsync(userManager, dto.UserId, dto.Code);
            if (user == null || token == null)
            {
                audit.Log(SecurityEvent.PasswordResetCompleted, success: false, userId: user?.Id, detail: "invalid link");
                return InvalidLink();
            }

            var result = await userManager.ResetPasswordAsync(user, token, dto.NewPassword ?? "");
            if (!result.Succeeded)
            {
                audit.Log(SecurityEvent.PasswordResetCompleted, success: false, userId: user.Id,
                    detail: string.Join(", ", result.Errors.Select(e => e.Code)));
                return ToAccountErrors(result);
            }

            // The link was mailed to the address, so it is confirmed now; a lockout ends too.
            await FinishRecoveryAsync(userManager, user);
            audit.Log(SecurityEvent.PasswordResetCompleted, userId: user.Id);
            return TypedResults.Ok();
        }

        async Task<Results<Ok, BadRequest<AccountErrorDto>>> AcceptInviteHandler(
            SetPasswordWithCodeDto dto,
            UserManager<ApplicationUser> userManager,
            AccountMailer mailer,
            SecurityAudit audit)
        {
            var (user, token) = await FindLinkUserAsync(userManager, dto.UserId, dto.Code);
            if (user == null || token == null ||
                !await userManager.VerifyUserTokenAsync(user, InviteTokenProvider<ApplicationUser>.ProviderName,
                    InviteTokenProvider<ApplicationUser>.Purpose, token))
            {
                audit.Log(SecurityEvent.InviteAccepted, success: false, userId: user?.Id, detail: "invalid link");
                return InvalidLink();
            }

            // Both change the security stamp, which invalidates the invite link.
            IdentityResult result;
            if (await userManager.HasPasswordAsync(user))
                result = await userManager.ResetPasswordAsync(user, await userManager.GeneratePasswordResetTokenAsync(user), dto.NewPassword ?? "");
            else
                result = await userManager.AddPasswordAsync(user, dto.NewPassword ?? "");
            if (!result.Succeeded)
            {
                audit.Log(SecurityEvent.InviteAccepted, success: false, userId: user.Id,
                    detail: string.Join(", ", result.Errors.Select(e => e.Code)));
                return ToAccountErrors(result);
            }

            await FinishRecoveryAsync(userManager, user);
            audit.Log(SecurityEvent.InviteAccepted, userId: user.Id);
            await mailer.SendAccountCreatedAsync(user);
            return TypedResults.Ok();
        }

        async Task<Results<Ok, BadRequest<AccountErrorDto>>> ConfirmEmailHandler(
            ConfirmEmailDto dto,
            UserManager<ApplicationUser> userManager,
            SecurityAudit audit)
        {
            var (user, token) = await FindLinkUserAsync(userManager, dto.UserId, dto.Code);
            if (user == null || token == null)
            {
                audit.Log(SecurityEvent.EmailConfirmed, success: false, userId: user?.Id, detail: "invalid link");
                return InvalidLink();
            }

            var result = await userManager.ConfirmEmailAsync(user, token);
            audit.Log(SecurityEvent.EmailConfirmed, success: result.Succeeded, userId: user.Id);
            return result.Succeeded ? TypedResults.Ok() : ToAccountErrors(result);
        }

        // The user of a link, with the decoded token; deactivated users can't use links.
        async Task<(ApplicationUser? User, string? Token)> FindLinkUserAsync(
            UserManager<ApplicationUser> userManager, string? userId, string? code)
        {
            var user = string.IsNullOrWhiteSpace(userId) ? null : await userManager.FindByIdAsync(userId);
            if (user == null || user.DeactivatedAt != null)
                return (null, null);
            return (user, AccountMailer.DecodeToken(code));
        }

        async Task FinishRecoveryAsync(UserManager<ApplicationUser> userManager, ApplicationUser user)
        {
            if (!user.EmailConfirmed)
            {
                user.EmailConfirmed = true;
                await userManager.UpdateAsync(user);
            }
            await userManager.SetLockoutEndDateAsync(user, null);
            await userManager.ResetAccessFailedCountAsync(user);
        }

        // 403 { errors: [code] }: the credentials are right, but the account may not sign in.
        static JsonHttpResult<AccountErrorDto> LoginRefused(string code)
            => TypedResults.Json(new AccountErrorDto { Errors = [code] }, statusCode: StatusCodes.Status403Forbidden);

        async Task<Results<Ok<ApplicationInfoDto>, NotFound>> ApplicationInfoHandler(
            string clientId,
            IOpenIddictApplicationManager applicationManager)
        {
            var application = await applicationManager.FindByClientIdAsync(clientId);
            if (application == null)
                return TypedResults.NotFound();

            // Back to the application: its post-logout page, else the origin it signs in from.
            string? url = (await applicationManager.GetPostLogoutRedirectUrisAsync(application))
                .FirstOrDefault(u => ApplicationOrigins.TryGetOrigin(u, out _));
            if (url == null)
            {
                foreach (var uri in await applicationManager.GetRedirectUrisAsync(application))
                {
                    if (ApplicationOrigins.TryGetOrigin(uri, out var origin))
                    {
                        url = origin + "/";
                        break;
                    }
                }
            }

            return TypedResults.Ok(new ApplicationInfoDto
            {
                DisplayName = await applicationManager.GetDisplayNameAsync(application)
                    ?? await applicationManager.GetClientIdAsync(application) ?? clientId,
                Url = url,
            });
        }

        static BadRequest<AccountErrorDto> InvalidLink()
            => TypedResults.BadRequest(new AccountErrorDto { Errors = ["invalid-link"] });

        static BadRequest<AccountErrorDto> ToAccountErrors(IdentityResult result)
            => TypedResults.BadRequest(new AccountErrorDto
            {
                Errors = result.Errors
                    .Select(e => e.Code switch
                    {
                        "InvalidToken" => "invalid-link",
                        _ when e.Code.StartsWith("Password", StringComparison.Ordinal) => "password-too-weak",
                        _ => "failed",
                    })
                    .Distinct()
                    .ToList(),
            });

        async Task LogoutHandler(SignInManager<ApplicationUser> signInManager, SecurityAudit audit)
        {
            audit.Log(SecurityEvent.Logout);
            await signInManager.SignOutAsync();
        }

        #endregion

        return app;
    }


}

using Humanizer;
using Identity.App.Data;
using Identity.App.EndPoints.Identity.Models;
using Identity.App.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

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
            .AllowAnonymous();

        group.MapPost("/logout", LogoutHandler)
            .WithName("Logout")
            .RequireAuthorization();

        group.MapPost("/passkey/options", PasskeyOptionsHandler)
            .WithName("PasskeyOptions")
            .AllowAnonymous();

        group.MapPost("/passkey/login", PasskeyLoginHandler)
            .WithName("PasskeyLogin")
            .AllowAnonymous();

        group.MapPost("/passkey/register/options", PasskeyRegisterOptionsHandler)
            .WithName("PasskeyRegisterOptions")
            .RequireAuthorization();

        group.MapPost("/passkey/register", PasskeyRegisterHandler)
            .WithName("PasskeyRegister")
            .RequireAuthorization();


        #region Handlers


        async Task<IResult> LoginHandler(
                       LoginRequest dto,

                       SignInManager<ApplicationUser> signInManager,
                       UserManager<ApplicationUser> userManager,
                       HttpContext httpContext)
        {
            var user = await userManager.FindByEmailAsync(dto.Email);

            var isPersistent = true;

            if (string.IsNullOrWhiteSpace(user?.UserName))
            {
                await Task.Delay(Random.Shared.Next(100, 500));
                return Results.Unauthorized();
            }

            var result = await signInManager.PasswordSignInAsync(user.UserName, dto.Password, isPersistent, false);

            if (result.RequiresTwoFactor)
            {
                if (!string.IsNullOrEmpty(dto.TwoFactorCode))
                {
                    result = await signInManager.TwoFactorAuthenticatorSignInAsync(dto.TwoFactorCode, isPersistent, rememberClient: isPersistent);
                }
                else if (!string.IsNullOrEmpty(dto.TwoFactorRecoveryCode))
                {
                    result = await signInManager.TwoFactorRecoveryCodeSignInAsync(dto.TwoFactorRecoveryCode);
                }
                if (!result.Succeeded)
                    return Results.Accepted("Otp Required");
            }

            //var user = await userManager.FindByEmailAsync("admin@localhost");

            //await signInManager.SignInAsync(user, true);
            if (!result.Succeeded)
                return Results.Unauthorized();

            return Results.Ok("Logged In");
        }

        async Task LogoutHandler(SignInManager<ApplicationUser> signInManager)
        {
            await signInManager.SignOutAsync();
        }

        async Task<IResult> PasskeyOptionsHandler(
            PasskeyOptionsRequest dto,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext dbContext,
            PasskeyConfiguration config,
            HttpContext httpContext)
        {
            var user = await userManager.FindByEmailAsync(dto.Email);
            if (user == null)
            {
                await Task.Delay(Random.Shared.Next(100, 500));
                return Results.NotFound(new { error = "User not found" });
            }

            var credentials = await dbContext.PasskeyCredentials
                .Where(c => c.UserId == user.Id)
                .ToListAsync();

            if (!credentials.Any())
            {
                return Results.BadRequest(new { error = "No passkeys registered for this user" });
            }

            // Generate challenge
            var challenge = RandomNumberGenerator.GetBytes(32);
            var challengeBase64 = Convert.ToBase64String(challenge);

            // Store challenge in session
            httpContext.Session.SetString("passkey.challenge", challengeBase64);
            httpContext.Session.SetString("passkey.userId", user.Id);

            var options = new
            {
                challenge = challengeBase64,
                timeout = 60000,
                rpId = config.RpId,
                allowCredentials = credentials.Select(c => new
                {
                    type = "public-key",
                    id = Convert.ToBase64String(c.CredentialId)
                }).ToList(),
                userVerification = "preferred"
            };

            return Results.Ok(options);
        }

        async Task<IResult> PasskeyLoginHandler(
            PasskeyLoginRequest dto,
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            ApplicationDbContext dbContext,
            HttpContext httpContext)
        {
            try
            {
                var storedChallenge = httpContext.Session.GetString("passkey.challenge");
                var storedUserId = httpContext.Session.GetString("passkey.userId");

                if (string.IsNullOrEmpty(storedChallenge) || string.IsNullOrEmpty(storedUserId))
                {
                    return Results.BadRequest(new { error = "Challenge not found. Please request options first." });
                }

                var credentialId = Convert.FromBase64String(dto.CredentialIdBase64);
                var credential = await dbContext.PasskeyCredentials
                    .Include(c => c.User)
                    .FirstOrDefaultAsync(c => c.CredentialId == credentialId && c.UserId == storedUserId);

                if (credential == null)
                {
                    return Results.Unauthorized();
                }

                // In a production system, you would verify the signature here
                // This is a simplified version for demonstration
                // You would need to:
                // 1. Parse the client data JSON and verify the challenge
                // 2. Verify the authenticator data
                // 3. Verify the signature using the public key
                
                var clientDataJson = Encoding.UTF8.GetString(Convert.FromBase64String(dto.ClientDataJsonBase64));
                var clientData = JsonSerializer.Deserialize<JsonElement>(clientDataJson);
                
                if (clientData.TryGetProperty("challenge", out var challengeElement))
                {
                    var receivedChallenge = challengeElement.GetString();
                    if (receivedChallenge != storedChallenge)
                    {
                        return Results.BadRequest(new { error = "Challenge mismatch" });
                    }
                }
                else
                {
                    return Results.BadRequest(new { error = "Invalid client data" });
                }

                // Update signature counter (simplified)
                credential.SignatureCounter++;
                await dbContext.SaveChangesAsync();

                if (credential.User != null)
                {
                    await signInManager.SignInAsync(credential.User, isPersistent: true);
                    httpContext.Session.Remove("passkey.challenge");
                    httpContext.Session.Remove("passkey.userId");
                    return Results.Ok(new { message = "Logged in with passkey" });
                }

                return Results.Unauthorized();
            }
            catch (Exception ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }

        async Task<IResult> PasskeyRegisterOptionsHandler(
            PasskeyRegisterOptionsRequest dto,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext dbContext,
            PasskeyConfiguration config,
            HttpContext httpContext)
        {
            var user = await userManager.GetUserAsync(httpContext.User);
            if (user == null)
            {
                return Results.Unauthorized();
            }

            var existingKeys = await dbContext.PasskeyCredentials
                .Where(c => c.UserId == user.Id)
                .ToListAsync();

            // Generate challenge
            var challenge = RandomNumberGenerator.GetBytes(32);
            var challengeBase64 = Convert.ToBase64String(challenge);
            var userIdBytes = Encoding.UTF8.GetBytes(user.Id);

            // Store challenge in session
            httpContext.Session.SetString("passkey.register.challenge", challengeBase64);
            httpContext.Session.SetString("passkey.register.userId", user.Id);

            var options = new
            {
                challenge = challengeBase64,
                rp = new
                {
                    name = config.RpName,
                    id = config.RpId
                },
                user = new
                {
                    id = Convert.ToBase64String(userIdBytes),
                    name = user.Email ?? user.UserName,
                    displayName = user.Email ?? user.UserName
                },
                pubKeyCredParams = new[]
                {
                    new { type = "public-key", alg = -7 },  // ES256
                    new { type = "public-key", alg = -257 } // RS256
                },
                timeout = 60000,
                attestation = "none",
                excludeCredentials = existingKeys.Select(k => new
                {
                    type = "public-key",
                    id = Convert.ToBase64String(k.CredentialId)
                }).ToList(),
                authenticatorSelection = new
                {
                    authenticatorAttachment = "platform",
                    requireResidentKey = false,
                    userVerification = "preferred"
                }
            };

            return Results.Ok(options);
        }

        async Task<IResult> PasskeyRegisterHandler(
            PasskeyRegisterRequest dto,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext dbContext,
            HttpContext httpContext)
        {
            try
            {
                var user = await userManager.GetUserAsync(httpContext.User);
                if (user == null)
                {
                    return Results.Unauthorized();
                }

                var storedChallenge = httpContext.Session.GetString("passkey.register.challenge");
                var storedUserId = httpContext.Session.GetString("passkey.register.userId");

                if (string.IsNullOrEmpty(storedChallenge) || storedUserId != user.Id)
                {
                    return Results.BadRequest(new { error = "Challenge not found or user mismatch. Please request options first." });
                }

                // Verify the client data contains the correct challenge
                var clientDataJson = Encoding.UTF8.GetString(Convert.FromBase64String(dto.ClientDataJsonBase64));
                var clientData = JsonSerializer.Deserialize<JsonElement>(clientDataJson);

                if (clientData.TryGetProperty("challenge", out var challengeElement))
                {
                    var receivedChallenge = challengeElement.GetString();
                    if (receivedChallenge != storedChallenge)
                    {
                        return Results.BadRequest(new { error = "Challenge mismatch" });
                    }
                }
                else
                {
                    return Results.BadRequest(new { error = "Invalid client data" });
                }

                // In production, you would parse the attestation object to extract:
                // - Public key
                // - Authenticator data
                // - Signature
                // For this simplified version, we'll store minimal data

                var credentialId = Convert.FromBase64String(dto.CredentialIdBase64);
                var attestationObject = Convert.FromBase64String(dto.AttestationObjectBase64);

                // Extract public key from attestation object (simplified - in production use CBOR parsing)
                // For now, we'll store the attestation object as the public key
                
                var credential = new PasskeyCredential
                {
                    UserId = user.Id,
                    CredentialId = credentialId,
                    PublicKey = attestationObject, // In production, parse this properly
                    UserHandle = Encoding.UTF8.GetBytes(user.Id),
                    SignatureCounter = 0,
                    CredType = "public-key",
                    RegistrationDate = DateTime.UtcNow,
                    AaGuid = Guid.NewGuid().ToString(), // In production, extract from attestation
                    DeviceName = dto.DeviceName
                };

                dbContext.PasskeyCredentials.Add(credential);
                await dbContext.SaveChangesAsync();

                httpContext.Session.Remove("passkey.register.challenge");
                httpContext.Session.Remove("passkey.register.userId");

                return Results.Ok(new { 
                    message = "Passkey registered successfully", 
                    credentialId = Convert.ToBase64String(credential.CredentialId),
                    deviceName = credential.DeviceName
                });
            }
            catch (Exception ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }

        #endregion

        return app;
    }


}

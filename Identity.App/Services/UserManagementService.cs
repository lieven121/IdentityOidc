using Identity.App.Data;
using Identity.App.Email;
using Identity.App.EndPoints.External.Models;
using Identity.App.Helpers;
using Identity.App.Models;
using Identity.App.Models.Consts;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Text.Encodings.Web;

namespace Identity.App.Services;

[RegisterScoped]
public class UserManagementService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _dbContext;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly SecurityAudit _audit;
    private readonly ConfigEntries _configEntries;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly AccountMailer _mailer;
    private readonly ILogger<UserManagementService> _logger;
    private readonly ApiMessages _messages;

    public UserManagementService(
        UserManager<ApplicationUser> userManager,
        ApplicationDbContext dbContext,
        RoleManager<IdentityRole> roleManager,
        SecurityAudit audit,
        ConfigEntries configEntries,
        IHttpContextAccessor httpContextAccessor,
        AccountMailer mailer,
        ILogger<UserManagementService> logger,
        ApiMessages messages)
    {
        _userManager = userManager;
        _dbContext = dbContext;
        _roleManager = roleManager;
        _audit = audit;
        _configEntries = configEntries;
        _httpContextAccessor = httpContextAccessor;
        _mailer = mailer;
        _logger = logger;
        _messages = messages;
    }

    public async Task<Results<Ok<EndPoints.Users.Models.UserDto?>, NotFound>> GetUserByEmail(string email, bool returnNullWhenNotFound = false)
    {
        var user = await _userManager.FindByEmailAsync(email);
        if (user is null)
        {
            if (returnNullWhenNotFound)
                return TypedResults.Ok<EndPoints.Users.Models.UserDto?>(null);
            return TypedResults.NotFound();
        }
        return TypedResults.Ok<EndPoints.Users.Models.UserDto?>(await ToDtoAsync(user));
    }

    public async Task<Results<Ok<EndPoints.Users.Models.UserDto?>, NotFound>> GetUserById(string id, bool returnNullWhenNotFound = false)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
        {
            if (returnNullWhenNotFound)
                return TypedResults.Ok<EndPoints.Users.Models.UserDto?>(null);
            return TypedResults.NotFound();
        }
        return TypedResults.Ok<EndPoints.Users.Models.UserDto?>(await ToDtoAsync(user));
    }

    public async Task<Results<Ok<ResultPage<EndPoints.Users.Models.UserDto>>, ForbidHttpResult>> GetUsers(UsersFilter? filter = null)
    {
        var qry = await FilterAsync(filter);

        qry = OrderUsers(qry, filter?.SortBy ?? UserSortField.Email, filter?.SortDescending ?? false);

        var count = await qry.CountAsync();

        var pageSize = Math.Clamp(filter?.PageSize ?? 50, 1, 100);
        var page = Math.Max(filter?.Page ?? 0, 0);

        var users = await qry
            .Skip(page * pageSize)
            .Take(pageSize)
            .ToListAsync();

        // One query for the roles of the whole page.
        var userIds = users.Select(u => u.Id).ToList();
        var roles = (await _dbContext.UserRoles
                .Where(ur => userIds.Contains(ur.UserId))
                .Join(_dbContext.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name })
                .ToListAsync())
            .Where(x => x.Name != null)
            .ToLookup(x => x.UserId, x => x.Name!);

        var items = users.Select(u => ToDto(u, roles[u.Id])).ToList();

        return TypedResults.Ok(new ResultPage<EndPoints.Users.Models.UserDto>
        {
            Items = items,
            TotalCount = count,
        });
    }

    /// <summary>The users matching the filter (search, role, status), unsorted and unpaged.</summary>
    public async Task<IQueryable<ApplicationUser>> FilterAsync(UsersFilter? filter)
    {
        var qry = _userManager.Users.AsQueryable();
        if (filter == null)
            return qry;

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim().ToLower();
            qry = qry.Where(q =>
                (q.Email != null && q.Email.ToLower().Contains(search)) ||
                (q.UserName != null && q.UserName.ToLower().Contains(search)));
        }

        if (!string.IsNullOrWhiteSpace(filter.Username))
        {
            var username = filter.Username.Trim().ToLower();
            qry = qry.Where(q => q.UserName != null && q.UserName.ToLower().Contains(username));
        }

        if (!string.IsNullOrWhiteSpace(filter.Email))
        {
            var email = filter.Email.Trim().ToLower();
            qry = qry.Where(q => q.Email != null && q.Email.ToLower().Contains(email));
        }

        if (!string.IsNullOrWhiteSpace(filter.Role))
        {
            var normalizedRole = _roleManager.NormalizeKey(filter.Role.Trim());
            var roleUserIds = _dbContext.UserRoles
                .Join(_dbContext.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.NormalizedName })
                .Where(x => x.NormalizedName == normalizedRole)
                .Select(x => x.UserId);
            qry = qry.Where(q => roleUserIds.Contains(q.Id));
        }

        if (filter.Status != UserStatusFilter.All)
        {
            // SQLite can't compare DateTimeOffset values, so the (few) locked-out users are found in memory.
            var now = DateTimeOffset.UtcNow;
            var lockedIds = (await _userManager.Users
                    .Where(u => u.LockoutEnd != null)
                    .Select(u => new { u.Id, u.LockoutEnd })
                    .ToListAsync())
                .Where(u => u.LockoutEnd > now)
                .Select(u => u.Id)
                .ToList();

            qry = filter.Status switch
            {
                UserStatusFilter.Deactivated => qry.Where(q => q.DeactivatedAt != null),
                UserStatusFilter.Locked => qry.Where(q => lockedIds.Contains(q.Id)),
                UserStatusFilter.Unconfirmed => qry.Where(q => q.DeactivatedAt == null && !q.EmailConfirmed),
                UserStatusFilter.PendingInvite => qry.Where(q => q.DeactivatedAt == null && !q.EmailConfirmed && q.PasswordHash == null),
                UserStatusFilter.NoTwoFactor => qry.Where(q => q.DeactivatedAt == null && !q.TwoFactorEnabled &&
                    !_dbContext.UserPasskeys.Any(p => p.UserId == q.Id)),
                _ => qry.Where(q => q.DeactivatedAt == null && !lockedIds.Contains(q.Id)),
            };
        }

        return qry;
    }

    // Always a total order (Id last), so paging is stable.
    public static IQueryable<ApplicationUser> OrderUsers(IQueryable<ApplicationUser> qry, UserSortField sortBy, bool descending)
    {
        IOrderedQueryable<ApplicationUser> ordered = sortBy switch
        {
            UserSortField.Username => descending ? qry.OrderByDescending(u => u.NormalizedUserName) : qry.OrderBy(u => u.NormalizedUserName),
            UserSortField.EmailConfirmed => descending ? qry.OrderByDescending(u => u.EmailConfirmed) : qry.OrderBy(u => u.EmailConfirmed),
            UserSortField.TwoFactorEnabled => descending ? qry.OrderByDescending(u => u.TwoFactorEnabled) : qry.OrderBy(u => u.TwoFactorEnabled),
            _ => descending ? qry.OrderByDescending(u => u.NormalizedEmail) : qry.OrderBy(u => u.NormalizedEmail),
        };
        if (sortBy != UserSortField.Email)
            ordered = ordered.ThenBy(u => u.NormalizedEmail);
        return ordered.ThenBy(u => u.Id);
    }

    public async Task<Results<Ok<EndPoints.Users.Models.UserDto>, Conflict>> CreateUser(CreateUserDto createUserDto)
    {
        var result = await _userManager.FindByEmailAsync(createUserDto.Email);
        if (result != null)
            return TypedResults.Conflict();

        // An invited user confirms the address by accepting the invite.
        var invite = createUserDto.SendInvite;
        var user = new ApplicationUser
        {
            Email = createUserDto.Email,
            EmailConfirmed = createUserDto.EmailConfirmed && !(invite && string.IsNullOrWhiteSpace(createUserDto.Password)),
            UserName = createUserDto.Username,
        };

        var res = await _userManager.CreateAsync(user);
        if (!res.Succeeded)
        {
            _logger.LogError("Failed to create user {Email}: {Errors}", user.Email, string.Join(", ", res.Errors.Select(e => e.Description)));
            _audit.Log(SecurityEvent.UserCreated, success: false, detail: $"email '{user.Email}'");
            return TypedResults.Conflict();
        }

        _audit.Log(SecurityEvent.UserCreated, userId: user.Id, detail: $"email '{user.Email}'");

        if (!string.IsNullOrWhiteSpace(createUserDto.Password))
        {
            var passwordResult = await _userManager.AddPasswordAsync(user, createUserDto.Password);
            if (!passwordResult.Succeeded)
                _logger.LogWarning("User {UserId} created without password: {Errors}", user.Id, string.Join(", ", passwordResult.Errors.Select(e => e.Description)));
        }

        // Best effort: the user exists either way and the mail can be sent again.
        if (invite)
            await _mailer.SendInviteAsync(user);
        else if (!user.EmailConfirmed)
            await _mailer.SendEmailConfirmationAsync(user);

        return TypedResults.Ok(await ToDtoAsync(user));
    }

    public async Task<Results<Ok<EndPoints.Users.Models.UserDto>, Conflict>> UpdateUserById(string userId, UpdateUserDto updateUserDto)
    {
        var user = await _userManager.FindByIdAsync(userId);
        return await UpdateUser(user, updateUserDto);
    }

    public async Task<Results<Ok<EndPoints.Users.Models.UserDto>, Conflict>> UpdateUserByEmail(string email, UpdateUserDto updateUserDto)
    {
        var user = await _userManager.FindByEmailAsync(email);
        return await UpdateUser(user, updateUserDto);
    }

    private async Task<Results<Ok<EndPoints.Users.Models.UserDto>, Conflict>> UpdateUser(ApplicationUser? user, UpdateUserDto updateUserDto)
    {
        if (user is null)
        {
            return TypedResults.Conflict();
        }

        var oldUserName = user.UserName;
        var oldEmail = user.Email;
        var changes = new List<string>();

        if (!string.IsNullOrWhiteSpace(updateUserDto.Username) && updateUserDto.Username.Trim() != user.UserName)
        {
            user.UserName = updateUserDto.Username.Trim();
            changes.Add($"username '{oldUserName}' -> '{user.UserName}'");
        }

        var newEmail = updateUserDto.Email?.Trim();
        if (!string.IsNullOrWhiteSpace(newEmail) && !string.Equals(newEmail, user.Email, StringComparison.OrdinalIgnoreCase))
        {
            // A configured user is matched on email by the startup worker; renaming it would recreate it.
            if (_configEntries.IsConfigUser(user.Email))
            {
                _audit.Log(SecurityEvent.UserUpdated, success: false, userId: user.Id, detail: "email of a configured user");
                return TypedResults.Conflict();
            }
            var existing = await _userManager.FindByEmailAsync(newEmail);
            if (existing != null && existing.Id != user.Id)
            {
                _audit.Log(SecurityEvent.UserUpdated, success: false, userId: user.Id, detail: "email already in use");
                return TypedResults.Conflict();
            }
            user.Email = newEmail;
            user.EmailConfirmed = updateUserDto.EmailConfirmed ?? false;
            changes.Add($"email '{oldEmail}' -> '{newEmail}'");
        }
        else if (updateUserDto.EmailConfirmed is { } confirmed && confirmed != user.EmailConfirmed)
        {
            user.EmailConfirmed = confirmed;
            changes.Add($"email confirmed {confirmed}");
        }

        if (changes.Count == 0)
            return TypedResults.Ok(await ToDtoAsync(user));

        // UpdateAsync normalizes the name and email and validates uniqueness.
        var result = await _userManager.UpdateAsync(user);

        if (!result.Succeeded)
        {
            _logger.LogError("Failed to update user {UserId}: {Errors}", user.Id, string.Join(", ", result.Errors.Select(e => e.Description)));
            _audit.Log(SecurityEvent.UserUpdated, success: false, userId: user.Id);
            return TypedResults.Conflict();
        }

        if (!string.Equals(oldEmail, user.Email, StringComparison.OrdinalIgnoreCase))
        {
            await _userManager.UpdateSecurityStampAsync(user);
            if (!user.EmailConfirmed)
                await _mailer.SendEmailConfirmationAsync(user);
        }

        _audit.Log(SecurityEvent.UserUpdated, userId: user.Id, detail: string.Join("; ", changes));

        return TypedResults.Ok(await ToDtoAsync(user));
    }

    public async Task<Results<Ok<EndPoints.Users.Models.UserDto>, BadRequest, Conflict, ProblemHttpResult>> ResetPasswordById(string userId, ResetPasswordDto resetPasswordDto)
    {
        var user = await _userManager.FindByIdAsync(userId);
        return await ResetPassword(user, resetPasswordDto);
    }

    public async Task<Results<Ok<EndPoints.Users.Models.UserDto>, BadRequest, Conflict, ProblemHttpResult>> ResetPasswordByEmail(string email, ResetPasswordDto resetPasswordDto)
    {
        var user = await _userManager.FindByEmailAsync(email);
        return await ResetPassword(user, resetPasswordDto);
    }

    /// <summary>
    /// No password and not silent: mails a reset link and leaves the password as is. No password and
    /// silent: sets a random password. A password: sets it, and mails a notice unless silent.
    /// </summary>
    private async Task<Results<Ok<EndPoints.Users.Models.UserDto>, BadRequest, Conflict, ProblemHttpResult>> ResetPassword(ApplicationUser? user, ResetPasswordDto resetPasswordDto)
    {
        if (user is null)
        {
            return TypedResults.Conflict();
        }

        var silent = resetPasswordDto?.ResetSilent ?? false;
        if (string.IsNullOrEmpty(resetPasswordDto?.NewPassword) && !silent)
        {
            if (!await _mailer.SendPasswordResetLinkAsync(user))
                return TypedResults.Problem(_messages.Get("password-reset.send-failed"), statusCode: StatusCodes.Status502BadGateway);
            return TypedResults.Ok(await ToDtoAsync(user));
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);

        var password = !string.IsNullOrEmpty(resetPasswordDto?.NewPassword) ? resetPasswordDto.NewPassword : PasswordGenerator.QuicklyGeneratePassword(16, 24);

        var result = await _userManager.ResetPasswordAsync(user, token, password);
        if (!result.Succeeded)
        {
            _audit.Log(SecurityEvent.PasswordReset, success: false, userId: user.Id,
                detail: string.Join(", ", result.Errors.Select(e => e.Code)));
            return TypedResults.BadRequest();
        }

        _audit.Log(SecurityEvent.PasswordReset, userId: user.Id,
            detail: string.IsNullOrEmpty(resetPasswordDto?.NewPassword) ? "random password" : "password supplied");
        if (!silent)
            await _mailer.SendPasswordResetNoticeAsync(user);
        return TypedResults.Ok(await ToDtoAsync(user));
    }

    /// <summary>Mails an invite link to choose a password. Null when sent, else an error code.</summary>
    public async Task<string?> InviteUserAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return "user-not-found";
        if (user.DeactivatedAt != null) return "deactivated";
        return await _mailer.SendInviteAsync(user) ? null : "mail-failed";
    }

    public async Task<List<EndPoints.Admin.Models.BulkUserResultDto>> BulkInviteAsync(EndPoints.Admin.Models.BulkUsersDto dto)
    {
        var results = new List<EndPoints.Admin.Models.BulkUserResultDto>();
        foreach (var userId in dto.UserIds.Distinct().Take(MaxBulkUsers))
        {
            var error = await InviteUserAsync(userId);
            results.Add(new EndPoints.Admin.Models.BulkUserResultDto { UserId = userId, Succeeded = error == null, Error = error });
        }
        return results;
    }

    public async Task<RoleMembershipResult> AddUserToRoleByIdAsync(string userId, string roleName)
        => await ChangeRoleMembershipAsync(await _userManager.FindByIdAsync(userId), roleName, add: true);

    public async Task<RoleMembershipResult> AddUserToRoleByEmailAsync(string email, string roleName)
        => await ChangeRoleMembershipAsync(await _userManager.FindByEmailAsync(email), roleName, add: true);

    public async Task<RoleMembershipResult> RemoveUserFromRoleByIdAsync(string userId, string roleName)
        => await ChangeRoleMembershipAsync(await _userManager.FindByIdAsync(userId), roleName, add: false);

    public async Task<RoleMembershipResult> RemoveUserFromRoleByEmailAsync(string email, string roleName)
        => await ChangeRoleMembershipAsync(await _userManager.FindByEmailAsync(email), roleName, add: false);

    private async Task<RoleMembershipResult> ChangeRoleMembershipAsync(ApplicationUser? user, string roleName, bool add)
    {
        if (user == null) return RoleMembershipResult.UserNotFound;

        // Roles are managed explicitly; an unknown name is a mistake, not a request to create one.
        var role = await _roleManager.FindByNameAsync(roleName);
        if (role?.Name == null) return RoleMembershipResult.RoleNotFound;

        if (await _userManager.IsInRoleAsync(user, role.Name) == add)
            return RoleMembershipResult.Ok;

        // The startup worker re-syncs configured users' roles, so a change here would be reverted.
        if (_configEntries.IsConfigUser(user.Email))
            return RoleMembershipResult.ConfigManaged;

        if (!add && string.Equals(role.Name, Roles.Admin, StringComparison.OrdinalIgnoreCase) &&
            user.Id == _userManager.GetUserId(_httpContextAccessor.HttpContext?.User ?? new()))
            return RoleMembershipResult.OwnAdminRole;

        var result = add
            ? await _userManager.AddToRoleAsync(user, role.Name)
            : await _userManager.RemoveFromRoleAsync(user, role.Name);
        _audit.Log(add ? SecurityEvent.RoleAdded : SecurityEvent.RoleRemoved, success: result.Succeeded,
            userId: user.Id, detail: $"role '{role.Name}'");
        return result.Succeeded ? RoleMembershipResult.Ok : RoleMembershipResult.Failed;
    }

    /// <summary>The maximum number of users in one bulk request.</summary>
    public const int MaxBulkUsers = 500;

    /// <summary>Adds and removes roles for several users; one result per user (the first failure wins).</summary>
    public async Task<List<EndPoints.Admin.Models.BulkUserResultDto>> BulkChangeRolesAsync(EndPoints.Admin.Models.BulkRolesDto dto)
    {
        var results = new List<EndPoints.Admin.Models.BulkUserResultDto>();
        foreach (var userId in dto.UserIds.Distinct().Take(MaxBulkUsers))
        {
            var user = await _userManager.FindByIdAsync(userId);
            var outcome = user == null ? RoleMembershipResult.UserNotFound : RoleMembershipResult.Ok;

            foreach (var role in dto.Add.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (outcome != RoleMembershipResult.Ok) break;
                outcome = await ChangeRoleMembershipAsync(user, role, add: true);
            }
            foreach (var role in dto.Remove.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (outcome != RoleMembershipResult.Ok) break;
                outcome = await ChangeRoleMembershipAsync(user, role, add: false);
            }

            results.Add(new EndPoints.Admin.Models.BulkUserResultDto
            {
                UserId = userId,
                Succeeded = outcome == RoleMembershipResult.Ok,
                Error = ToErrorCode(outcome),
            });
        }
        return results;
    }

    private static string? ToErrorCode(RoleMembershipResult result) => result switch
    {
        RoleMembershipResult.Ok => null,
        RoleMembershipResult.UserNotFound => "user-not-found",
        RoleMembershipResult.RoleNotFound => "role-not-found",
        RoleMembershipResult.ConfigManaged => "config-managed",
        RoleMembershipResult.OwnAdminRole => "own-admin-role",
        _ => "failed",
    };

    /// <summary>Ends a lockout after too many failed sign-ins. False when the user doesn't exist.</summary>
    public async Task<bool> UnlockUserAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return false;

        var result = await _userManager.SetLockoutEndDateAsync(user, null);
        if (result.Succeeded)
            await _userManager.ResetAccessFailedCountAsync(user);
        _audit.Log(SecurityEvent.UserUnlocked, success: result.Succeeded, userId: user.Id);
        return true;
    }

    public async Task<IList<string>> GetUserRolesByIdAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return new List<string>();
        return await _userManager.GetRolesAsync(user);
    }

    public async Task<IList<string>> GetUserRolesByEmailAsync(string email)
    {
        var user = await _userManager.FindByEmailAsync(email);
        if (user == null) return new List<string>();
        return await _userManager.GetRolesAsync(user);
    }

    public async Task<bool> IsUserInRoleByIdAsync(string userId, string roleName)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return false;
        return await _userManager.IsInRoleAsync(user, roleName);
    }

    public async Task<bool> IsUserInRoleByEmailAsync(string email, string roleName)
    {
        var user = await _userManager.FindByEmailAsync(email);
        if (user == null) return false;
        return await _userManager.IsInRoleAsync(user, roleName);
    }

    // Two-Factor Authentication Methods

    public async Task<EndPoints.Users.Models.TwoFactorStatusDto?> GetTwoFactorStatusAsync(ApplicationUser? user)
    {
        if (user == null) return null;

        var hasAuthenticator = await _userManager.GetAuthenticatorKeyAsync(user) != null;
        var recoveryCodesLeft = await _userManager.CountRecoveryCodesAsync(user);

        return new EndPoints.Users.Models.TwoFactorStatusDto
        {
            Is2faEnabled = user.TwoFactorEnabled,
            HasAuthenticator = hasAuthenticator,
            RecoveryCodesLeft = recoveryCodesLeft
        };
    }

    public async Task<EndPoints.Users.Models.TwoFactorSetupDto?> LoadSharedKeyAndQrCodeUriAsync(ApplicationUser? user, string appName)
    {
        if (user == null || user.Email == null) return null;

        var unformattedKey = await _userManager.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(unformattedKey))
        {
            await _userManager.ResetAuthenticatorKeyAsync(user);
            unformattedKey = await _userManager.GetAuthenticatorKeyAsync(user);
        }

        if (unformattedKey == null) return null;

        var sharedKey = FormatKey(unformattedKey);
        var authenticatorUri = GenerateQrCodeUri(user.Email, unformattedKey, appName);

        return new EndPoints.Users.Models.TwoFactorSetupDto
        {
            SharedKey = sharedKey,
            AuthenticatorUri = authenticatorUri
        };
    }

    public async Task<(bool Success, IEnumerable<string>? RecoveryCodes)> EnableTwoFactorAsync(ApplicationUser? user, string verificationCode)
    {
        if (user == null) return (false, null);

        var is2faTokenValid = await _userManager.VerifyTwoFactorTokenAsync(
            user, _userManager.Options.Tokens.AuthenticatorTokenProvider, verificationCode);

        if (!is2faTokenValid)
        {
            return (false, null);
        }

        await _userManager.SetTwoFactorEnabledAsync(user, true);
        
        var recoveryCodes = await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
        return (true, recoveryCodes);
    }

    // Accepts a current authenticator code, or an unused recovery code (which is consumed).
    public async Task<bool> VerifyTwoFactorCodeAsync(ApplicationUser? user, string? code)
    {
        if (user == null || string.IsNullOrWhiteSpace(code)) return false;

        var authenticatorCode = code.Replace(" ", string.Empty).Replace("-", string.Empty);
        if (await _userManager.VerifyTwoFactorTokenAsync(
                user, _userManager.Options.Tokens.AuthenticatorTokenProvider, authenticatorCode))
            return true;

        var result = await _userManager.RedeemTwoFactorRecoveryCodeAsync(user, code.Trim());
        return result.Succeeded;
    }

    public async Task<bool> DisableTwoFactorAsync(ApplicationUser? user)
    {
        if (user == null) return false;

        var result = await _userManager.SetTwoFactorEnabledAsync(user, false);
        return result.Succeeded;
    }

    public async Task<IEnumerable<string>?> GenerateNewRecoveryCodesAsync(ApplicationUser? user)
    {
        if (user == null) return null;

        var recoveryCodes = await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
        return recoveryCodes;
    }

    public async Task<bool> ResetTwoFactorByIdAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        return await ResetTwoFactorAsync(user);
    }

    public async Task<bool> ResetTwoFactorByEmailAsync(string email)
    {
        var user = await _userManager.FindByEmailAsync(email);
        return await ResetTwoFactorAsync(user);
    }

    private async Task<bool> ResetTwoFactorAsync(ApplicationUser? user)
    {
        if (user == null) return false;

        await _userManager.SetTwoFactorEnabledAsync(user, false);
        await _userManager.ResetAuthenticatorKeyAsync(user);

        // This is the lost-device path, so passkeys go too.
        var passkeys = await _userManager.GetPasskeysAsync(user);
        foreach (var passkey in passkeys)
            await _userManager.RemovePasskeyAsync(user, passkey.CredentialId);

        _audit.Log(SecurityEvent.TwoFactorReset, userId: user.Id,
            detail: passkeys.Count > 0 ? $"removed {passkeys.Count} passkey(s)" : null);
        return true;
    }

    /// <summary>The user as returned by the API, with their roles.</summary>
    public async Task<EndPoints.Users.Models.UserDto> ToDtoAsync(ApplicationUser user)
        => ToDto(user, await _userManager.GetRolesAsync(user));

    private static EndPoints.Users.Models.UserDto ToDto(ApplicationUser user, IEnumerable<string> roles) => new()
    {
        Id = user.Id,
        Email = user.Email ?? "",
        Username = user.UserName ?? "",
        EmailConfirmed = user.EmailConfirmed,
        TwoFactorEnabled = user.TwoFactorEnabled,
        LockedOut = user.LockoutEnd is { } lockoutEnd && lockoutEnd > DateTimeOffset.UtcNow,
        Deactivated = user.DeactivatedAt != null,
        Language = user.Language,
        Roles = roles.Order(StringComparer.OrdinalIgnoreCase).ToList(),
    };

    private static string FormatKey(string unformattedKey)
    {
        var result = new System.Text.StringBuilder();
        int currentPosition = 0;
        while (currentPosition + 4 < unformattedKey.Length)
        {
            result.Append(unformattedKey.AsSpan(currentPosition, 4)).Append(' ');
            currentPosition += 4;
        }
        if (currentPosition < unformattedKey.Length)
        {
            result.Append(unformattedKey.AsSpan(currentPosition));
        }

        return result.ToString().ToLowerInvariant();
    }

    private static string GenerateQrCodeUri(string email, string unformattedKey, string appName)
    {
        return string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            "otpauth://totp/{0}:{1}?secret={2}&issuer={0}&digits=6",
            UrlEncoder.Default.Encode(appName),
            UrlEncoder.Default.Encode(email),
            unformattedKey);
    }
}

public enum RoleMembershipResult
{
    Ok,
    UserNotFound,
    RoleNotFound,
    ConfigManaged,
    OwnAdminRole,
    Failed,
}

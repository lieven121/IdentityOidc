using Identity.App.Data;
using Identity.App.EndPoints.Admin.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Identity.App.Services;

/// <summary>
/// Deactivation of users. Admins deactivate globally: the user can't sign in, the security stamp
/// changes and every token and authorization is revoked. Machine-to-machine clients can only block
/// a user for scopes the client holds itself (UserScopeBlock): authorization and token requests
/// for those scopes are denied for the user, other applications keep working.
/// </summary>
[RegisterScoped]
public class UserDeactivationService(
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext dbContext,
    IOpenIddictApplicationManager applicationManager,
    IOpenIddictAuthorizationManager authorizationManager,
    IOpenIddictTokenManager tokenManager,
    IHttpContextAccessor httpContextAccessor,
    SecurityAudit audit)
{
    // Every application gets these; they can't be blocked.
    private static readonly HashSet<string> StandardScopes = new(StringComparer.Ordinal)
    {
        Scopes.OpenId, Scopes.OfflineAccess, Scopes.Email, Scopes.Profile, Scopes.Roles, Scopes.Phone, Scopes.Address,
    };

    /// <summary>Scopes that can be blocked: not standard and not an External API permission.</summary>
    public static bool IsBlockableScope(string? scope) =>
        !string.IsNullOrWhiteSpace(scope) && !StandardScopes.Contains(scope) && !Models.Consts.Scopes.IsApiScope(scope);

    /// <summary>Deactivates the user globally. Null when done, else an error code (user-not-found, own-account).</summary>
    public async Task<string?> DeactivateAsync(string userId)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user == null)
            return "user-not-found";
        if (user.Id == CurrentUserId())
        {
            audit.Log(SecurityEvent.UserDeactivated, success: false, userId: user.Id, detail: "own account");
            return "own-account";
        }
        if (user.DeactivatedAt != null)
            return null;

        user.DeactivatedAt = DateTimeOffset.UtcNow;
        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            audit.Log(SecurityEvent.UserDeactivated, success: false, userId: user.Id,
                detail: string.Join(", ", result.Errors.Select(e => e.Code)));
            return "failed";
        }

        // Ends cookie sessions at their next validation, and refreshes through the stamp check.
        await userManager.UpdateSecurityStampAsync(user);
        var tokens = await tokenManager.RevokeBySubjectAsync(user.Id);
        var authorizations = await authorizationManager.RevokeBySubjectAsync(user.Id);

        audit.Log(SecurityEvent.UserDeactivated, userId: user.Id,
            detail: $"revoked {tokens} token(s) and {authorizations} authorization(s)");
        return null;
    }

    /// <summary>Reactivates a globally deactivated user. Null when done, else user-not-found.</summary>
    public async Task<string?> ReactivateAsync(string userId)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user == null)
            return "user-not-found";
        if (user.DeactivatedAt == null)
            return null;

        user.DeactivatedAt = null;
        var result = await userManager.UpdateAsync(user);
        audit.Log(SecurityEvent.UserReactivated, success: result.Succeeded, userId: user.Id);
        return result.Succeeded ? null : "failed";
    }

    public async Task<List<BulkUserResultDto>> BulkAsync(BulkUsersDto dto, bool deactivate)
    {
        var results = new List<BulkUserResultDto>();
        foreach (var userId in dto.UserIds.Distinct().Take(UserManagementService.MaxBulkUsers))
        {
            var error = deactivate ? await DeactivateAsync(userId) : await ReactivateAsync(userId);
            results.Add(new BulkUserResultDto { UserId = userId, Succeeded = error == null, Error = error });
        }
        return results;
    }

    /// <summary>The user's scope blocks, or null when the user doesn't exist.</summary>
    public async Task<List<UserScopeBlockDto>?> GetBlocksAsync(string userId, IReadOnlyCollection<string>? onlyScopes = null)
    {
        if (await userManager.FindByIdAsync(userId) == null)
            return null;

        var blocks = await dbContext.UserScopeBlocks
            .Where(b => b.UserId == userId)
            .OrderBy(b => b.Scope)
            .ToListAsync();
        return blocks
            .Where(b => onlyScopes == null || onlyScopes.Contains(b.Scope))
            .Select(b => new UserScopeBlockDto { Scope = b.Scope, ClientId = b.ClientId, CreatedAt = b.CreatedAt })
            .ToList();
    }

    /// <summary>Removes one block (admin). False when there is no such block.</summary>
    public async Task<bool> RemoveBlockAsync(string userId, string scope)
    {
        var block = await dbContext.UserScopeBlocks.FindAsync(userId, scope);
        if (block == null)
            return false;

        dbContext.UserScopeBlocks.Remove(block);
        await dbContext.SaveChangesAsync();
        audit.Log(SecurityEvent.UserScopeUnblocked, userId: userId, detail: $"scope '{scope}' (created by '{block.ClientId}')");
        return true;
    }

    /// <summary>The blockable scopes the client holds itself (its non-standard scope permissions).</summary>
    public async Task<List<string>> GetClientScopesAsync(string clientId)
    {
        var application = await applicationManager.FindByClientIdAsync(clientId);
        if (application == null)
            return [];

        var descriptor = new OpenIddictApplicationDescriptor();
        await applicationManager.PopulateAsync(descriptor, application);
        return ApplicationDescriptorBuilder.GetScopes(descriptor).Where(IsBlockableScope).ToList();
    }

    /// <summary>
    /// Blocks (or unblocks) the user for scopes of the calling client: the requested scopes, or all
    /// the client's blockable scopes when none are given. A scope the client doesn't hold is
    /// forbidden.
    /// </summary>
    public async Task<ScopeBlockResult> ChangeClientBlocksAsync(string userId, string clientId, IReadOnlyCollection<string>? scopes, bool block)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user == null)
            return new(ScopeBlockOutcome.UserNotFound, []);

        var clientScopes = await GetClientScopesAsync(clientId);
        var requested = scopes is { Count: > 0 }
            ? scopes.Select(s => s.Trim()).Where(s => s.Length > 0).Distinct(StringComparer.Ordinal).ToList()
            : clientScopes;
        var foreign = requested.Where(s => !clientScopes.Contains(s, StringComparer.Ordinal)).ToList();
        if (foreign.Count > 0)
        {
            audit.Log(block ? SecurityEvent.UserScopeBlocked : SecurityEvent.UserScopeUnblocked, success: false,
                userId: user.Id, clientId: clientId, detail: $"scopes not held by the client: '{string.Join(' ', foreign)}'");
            return new(ScopeBlockOutcome.Forbidden, foreign);
        }
        if (requested.Count == 0)
            return new(ScopeBlockOutcome.NoScopes, []);

        var existing = await dbContext.UserScopeBlocks
            .Where(b => b.UserId == user.Id && requested.Contains(b.Scope))
            .ToListAsync();

        if (block)
        {
            foreach (var scope in requested.Where(s => existing.All(b => b.Scope != s)))
            {
                dbContext.UserScopeBlocks.Add(new UserScopeBlock
                {
                    UserId = user.Id,
                    Scope = scope,
                    ClientId = clientId,
                    CreatedAt = DateTimeOffset.UtcNow,
                });
            }
        }
        else
        {
            dbContext.UserScopeBlocks.RemoveRange(existing);
        }
        await dbContext.SaveChangesAsync();

        audit.Log(block ? SecurityEvent.UserScopeBlocked : SecurityEvent.UserScopeUnblocked, userId: user.Id,
            clientId: clientId, detail: $"scopes '{string.Join(' ', requested)}'");
        return new(ScopeBlockOutcome.Ok, requested);
    }

    /// <summary>The requested scopes the user is blocked for (empty when none).</summary>
    public async Task<List<string>> GetBlockedScopesAsync(string userId, IEnumerable<string> scopes)
    {
        var candidates = scopes.Where(IsBlockableScope).Distinct(StringComparer.Ordinal).ToList();
        if (candidates.Count == 0)
            return [];
        return await dbContext.UserScopeBlocks
            .Where(b => b.UserId == userId && candidates.Contains(b.Scope))
            .Select(b => b.Scope)
            .ToListAsync();
    }

    private string? CurrentUserId()
    {
        var principal = httpContextAccessor.HttpContext?.User;
        return principal == null ? null : userManager.GetUserId(principal);
    }
}

public enum ScopeBlockOutcome
{
    Ok,
    UserNotFound,
    /// <summary>A requested scope isn't held by the client.</summary>
    Forbidden,
    /// <summary>The client holds no blockable scopes.</summary>
    NoScopes,
}

public record ScopeBlockResult(ScopeBlockOutcome Outcome, List<string> Scopes);

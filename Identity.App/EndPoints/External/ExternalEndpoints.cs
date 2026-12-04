using Identity.App.EndPoints.Admin.Models;
using Identity.App.EndPoints.External.Models;
using Identity.App.EndPoints.Users;
using Identity.App.Models.Consts;
using Identity.App.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using OpenIddict.Abstractions;
using OpenIddict.Validation.AspNetCore;
using System.Security.Claims;

namespace Identity.App.EndPoints.External;

/// <summary>
/// The API for machine-to-machine (client credentials) clients. Every route requires one
/// permission scope (Scopes.Permissions) or the admin scope, which grants all of them.
/// </summary>
public static class ExternalEndpoints
{
    private const string PolicyPrefix = "External:";

    /// <summary>The name of the authorization policy for a permission scope.</summary>
    public static string PolicyFor(string permission) => PolicyPrefix + permission;

    /// <summary>
    /// Registers one policy per permission: a client credentials token (sub == client_id) with
    /// the admin scope or that permission.
    /// </summary>
    public static void AddPolicies(AuthorizationOptions options)
    {
        foreach (var permission in Scopes.Permissions)
        {
            options.AddPolicy(PolicyFor(permission), policy =>
            {
                policy.AddAuthenticationSchemes(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
                policy.RequireAuthenticatedUser();
                policy.RequireAssertion(context =>
                    IsClientToken(context.User) &&
                    (context.User.HasScope(Scopes.Admin) || context.User.HasScope(permission)));
            });
        }
    }

    // Only machine-to-machine tokens, whose subject is the client itself. Rejects user-delegated
    // tokens that happen to carry an API scope.
    private static bool IsClientToken(ClaimsPrincipal user)
    {
        var subject = user.GetClaim(OpenIddictConstants.Claims.Subject);
        var clientId = user.GetClaim(OpenIddictConstants.Claims.ClientId);
        return !string.IsNullOrEmpty(subject) && subject == clientId;
    }

    public static IEndpointRouteBuilder MapExternalEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("External")
            .WithTags("External")
            .WithName("External")

            .RequireAuthorization(policy =>
            {
                policy.AddAuthenticationSchemes(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
                policy.RequireAuthenticatedUser();
                policy.RequireAssertion(context => IsClientToken(context.User));
            }
            );

        const string prefix = "External/";
        group.RegisterUserAdminEndpoints(prefix, PolicyFor);

        group.MapGet("users/{userId}/roles", GetUserRolesHandler)
            .WithName($"{prefix}GetUserRoles")
            .RequireAuthorization(PolicyFor(Scopes.UsersRead));

        group.MapPost("users/{userId}/roles/{roleName}", AddUserToRoleHandler)
            .WithName($"{prefix}AddUserToRole")
            .RequireAuthorization(PolicyFor(Scopes.RolesAssign));

        group.MapDelete("users/{userId}/roles/{roleName}", RemoveUserFromRoleHandler)
            .WithName($"{prefix}RemoveUserFromRole")
            .RequireAuthorization(PolicyFor(Scopes.RolesAssign));

        group.MapPost("users/{userId}/invite", InviteUserHandler)
            .WithName($"{prefix}InviteUser")
            .RequireAuthorization(PolicyFor(Scopes.UsersInvite));

        // Scope-limited deactivation: a client blocks or unblocks a user for its own scopes only.
        group.MapPost("users/{userId}/deactivate", BlockUserHandler)
            .WithName($"{prefix}DeactivateUser")
            .RequireAuthorization(PolicyFor(Scopes.UsersDeactivate));

        group.MapPost("users/{userId}/reactivate", UnblockUserHandler)
            .WithName($"{prefix}ReactivateUser")
            .RequireAuthorization(PolicyFor(Scopes.UsersDeactivate));

        group.MapGet("users/{userId}/scope-blocks", GetScopeBlocksHandler)
            .WithName($"{prefix}GetScopeBlocks")
            .RequireAuthorization(PolicyFor(Scopes.UsersDeactivate));

        return app;
    }

    private static async Task<Results<Ok<IList<string>>, NotFound>> GetUserRolesHandler(
        [FromRoute] string userId,
        UserManagementService userManagementService)
    {
        var user = await userManagementService.GetUserById(userId, returnNullWhenNotFound: true);
        if (user.Result is not Ok<EndPoints.Users.Models.UserDto?> { Value: { } dto })
            return TypedResults.NotFound();
        return TypedResults.Ok<IList<string>>(dto.Roles);
    }

    private static Task<Results<Ok, BadRequest<string>, NotFound, Conflict<string>, ForbidHttpResult>> AddUserToRoleHandler(
        [FromRoute] string userId,
        [FromRoute] string roleName,
        HttpContext httpContext,
        UserManagementService userManagementService,
        TwoFactorPolicy twoFactorPolicy,
        SecurityAudit audit,
        ApiMessages messages)
        => ChangeRoleAsync(userId, roleName, add: true, httpContext, userManagementService, twoFactorPolicy, audit, messages);

    private static Task<Results<Ok, BadRequest<string>, NotFound, Conflict<string>, ForbidHttpResult>> RemoveUserFromRoleHandler(
        [FromRoute] string userId,
        [FromRoute] string roleName,
        HttpContext httpContext,
        UserManagementService userManagementService,
        TwoFactorPolicy twoFactorPolicy,
        SecurityAudit audit,
        ApiMessages messages)
        => ChangeRoleAsync(userId, roleName, add: false, httpContext, userManagementService, twoFactorPolicy, audit, messages);

    // The Admin role and roles that require 2FA are sensitive: changing them needs the admin scope,
    // not just identity:roles.assign.
    private static async Task<Results<Ok, BadRequest<string>, NotFound, Conflict<string>, ForbidHttpResult>> ChangeRoleAsync(
        string userId,
        string roleName,
        bool add,
        HttpContext httpContext,
        UserManagementService userManagementService,
        TwoFactorPolicy twoFactorPolicy,
        SecurityAudit audit,
        ApiMessages messages)
    {
        var sensitive = string.Equals(roleName, Roles.Admin, StringComparison.OrdinalIgnoreCase) ||
                        await twoFactorPolicy.IsRoleRequiredAsync(roleName);
        if (sensitive && !httpContext.User.HasScope(Scopes.Admin))
        {
            audit.Log(add ? SecurityEvent.RoleAdded : SecurityEvent.RoleRemoved, success: false, userId: userId,
                detail: $"role '{roleName}': requires the admin scope");
            return TypedResults.Forbid(authenticationSchemes: [OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme]);
        }

        var result = add
            ? await userManagementService.AddUserToRoleByIdAsync(userId, roleName)
            : await userManagementService.RemoveUserFromRoleByIdAsync(userId, roleName);
        return result switch
        {
            RoleMembershipResult.Ok => TypedResults.Ok(),
            RoleMembershipResult.UserNotFound => TypedResults.NotFound(),
            RoleMembershipResult.RoleNotFound => TypedResults.BadRequest(messages.Get("role.not-found")),
            RoleMembershipResult.ConfigManaged => TypedResults.Conflict(messages.Get("role-membership.config-managed")),
            _ => TypedResults.BadRequest(messages.Get("role-membership.failed")),
        };
    }

    private static Task<Results<Ok<ScopeBlockResultDto>, NotFound, BadRequest<string>, ForbidHttpResult>> BlockUserHandler(
        [FromRoute] string userId,
        [FromBody] ScopeBlockRequestDto? dto,
        HttpContext httpContext,
        UserDeactivationService deactivation,
        ApiMessages messages)
        => ChangeBlocksAsync(userId, dto, httpContext, deactivation, messages, block: true);

    private static Task<Results<Ok<ScopeBlockResultDto>, NotFound, BadRequest<string>, ForbidHttpResult>> UnblockUserHandler(
        [FromRoute] string userId,
        [FromBody] ScopeBlockRequestDto? dto,
        HttpContext httpContext,
        UserDeactivationService deactivation,
        ApiMessages messages)
        => ChangeBlocksAsync(userId, dto, httpContext, deactivation, messages, block: false);

    private static async Task<Results<Ok<ScopeBlockResultDto>, NotFound, BadRequest<string>, ForbidHttpResult>> ChangeBlocksAsync(
        string userId,
        ScopeBlockRequestDto? dto,
        HttpContext httpContext,
        UserDeactivationService deactivation,
        ApiMessages messages,
        bool block)
    {
        var clientId = httpContext.User.GetClaim(OpenIddictConstants.Claims.ClientId)!;
        var result = await deactivation.ChangeClientBlocksAsync(userId, clientId, dto?.Scopes, block);
        return result.Outcome switch
        {
            ScopeBlockOutcome.Ok => TypedResults.Ok(new ScopeBlockResultDto { Scopes = result.Scopes }),
            ScopeBlockOutcome.UserNotFound => TypedResults.NotFound(),
            ScopeBlockOutcome.Forbidden => TypedResults.Forbid(authenticationSchemes: [OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme]),
            _ => TypedResults.BadRequest(messages.Get("scope-block.no-scopes")),
        };
    }

    // Only the blocks for the calling client's own scopes.
    private static async Task<Results<Ok<List<UserScopeBlockDto>>, NotFound>> GetScopeBlocksHandler(
        [FromRoute] string userId,
        HttpContext httpContext,
        UserDeactivationService deactivation)
    {
        var clientId = httpContext.User.GetClaim(OpenIddictConstants.Claims.ClientId)!;
        var clientScopes = await deactivation.GetClientScopesAsync(clientId);
        return await deactivation.GetBlocksAsync(userId, clientScopes) is { } blocks
            ? TypedResults.Ok(blocks)
            : TypedResults.NotFound();
    }

    private static async Task<Results<Ok, NotFound, Conflict<string>, ProblemHttpResult>> InviteUserHandler(
        [FromRoute] string userId,
        UserManagementService userManagementService,
        ApiMessages messages)
        => await userManagementService.InviteUserAsync(userId) switch
        {
            null => TypedResults.Ok(),
            "user-not-found" => TypedResults.NotFound(),
            "deactivated" => TypedResults.Conflict(messages.Get("user.deactivated")),
            _ => TypedResults.Problem(messages.Get("invite.send-failed"), statusCode: StatusCodes.Status502BadGateway),
        };
}

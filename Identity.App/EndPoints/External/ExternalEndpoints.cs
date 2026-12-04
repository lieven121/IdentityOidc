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
        SecurityAudit audit)
        => ChangeRoleAsync(userId, roleName, add: true, httpContext, userManagementService, twoFactorPolicy, audit);

    private static Task<Results<Ok, BadRequest<string>, NotFound, Conflict<string>, ForbidHttpResult>> RemoveUserFromRoleHandler(
        [FromRoute] string userId,
        [FromRoute] string roleName,
        HttpContext httpContext,
        UserManagementService userManagementService,
        TwoFactorPolicy twoFactorPolicy,
        SecurityAudit audit)
        => ChangeRoleAsync(userId, roleName, add: false, httpContext, userManagementService, twoFactorPolicy, audit);

    // The Admin role and roles that require 2FA are sensitive: changing them needs the admin scope,
    // not just identity:roles.assign.
    private static async Task<Results<Ok, BadRequest<string>, NotFound, Conflict<string>, ForbidHttpResult>> ChangeRoleAsync(
        string userId,
        string roleName,
        bool add,
        HttpContext httpContext,
        UserManagementService userManagementService,
        TwoFactorPolicy twoFactorPolicy,
        SecurityAudit audit)
    {
        var sensitive = string.Equals(roleName, Roles.Admin, StringComparison.OrdinalIgnoreCase) ||
                        await twoFactorPolicy.IsRoleRequiredAsync(roleName);
        if (sensitive && !httpContext.User.HasScope(Scopes.Admin))
        {
            audit.Log(add ? SecurityEvent.RoleAdded : SecurityEvent.RoleRemoved, success: false, userId: userId,
                detail: $"role '{roleName}': requires the admin scope");
            return TypedResults.Forbid();
        }

        var result = add
            ? await userManagementService.AddUserToRoleByIdAsync(userId, roleName)
            : await userManagementService.RemoveUserFromRoleByIdAsync(userId, roleName);
        return result switch
        {
            RoleMembershipResult.Ok => TypedResults.Ok(),
            RoleMembershipResult.UserNotFound => TypedResults.NotFound(),
            RoleMembershipResult.RoleNotFound => TypedResults.BadRequest("The role does not exist."),
            RoleMembershipResult.ConfigManaged => TypedResults.Conflict("This user's roles are managed by configuration and can't be changed here."),
            _ => TypedResults.BadRequest("The role membership could not be changed."),
        };
    }

    private static async Task<Results<Ok, NotFound, Conflict<string>, ProblemHttpResult>> InviteUserHandler(
        [FromRoute] string userId,
        UserManagementService userManagementService)
        => await userManagementService.InviteUserAsync(userId) switch
        {
            null => TypedResults.Ok(),
            "user-not-found" => TypedResults.NotFound(),
            "deactivated" => TypedResults.Conflict("The user is deactivated."),
            _ => TypedResults.Problem("The invite could not be sent.", statusCode: StatusCodes.Status502BadGateway),
        };
}

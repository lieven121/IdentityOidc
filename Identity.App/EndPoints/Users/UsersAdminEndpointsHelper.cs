using Identity.App.EndPoints.External.Models;
using Identity.App.EndPoints.Users.Models;
using Identity.App.Models;
using Identity.App.Models.Consts;
using Identity.App.Services;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using UpdateUserDto = Identity.App.EndPoints.External.Models.UpdateUserDto;

namespace Identity.App.EndPoints.Users;

public static class UsersAdminEndpointsHelper
{
    /// <param name="policyFor">
    /// Maps a permission scope (Scopes.UsersRead, ...) to the authorization policy each route
    /// requires; null (Admin) adds none, the group's policy applies.
    /// </param>
    public static RouteGroupBuilder RegisterUserAdminEndpoints(this RouteGroupBuilder group, string prefix, Func<string, string>? policyFor = null)
    {
        group
            .RegisterUserAdminEndpointsRead(prefix, policyFor)
            .RegisterUserAdminEndpointsCreate(prefix, policyFor)
            .RegisterUserAdminEndpointsById(prefix, policyFor)
            .RegisterUserAdminEndpointsByEmail(prefix, policyFor);

        return group;
    }

    public static RouteGroupBuilder RegisterUserAdminEndpointsRead(this RouteGroupBuilder group, string prefix, Func<string, string>? policyFor = null)
    {
        group.MapGet("users", GetUsersHandler)
           .WithName($"{prefix}GetUsers")
           .RequirePermission(policyFor, Scopes.UsersRead);

        group.MapPost("users/search", GetUsersHandlerSearch)
            .WithName($"{prefix}GetUsersSearch")
            .RequirePermission(policyFor, Scopes.UsersRead);

        return group;
    }

    public static RouteGroupBuilder RegisterUserAdminEndpointsCreate(this RouteGroupBuilder group, string prefix, Func<string, string>? policyFor = null)
    {
        group.MapPost("users", CreateUserHandler)
            .WithName($"{prefix}CreateUser")
            .RequirePermission(policyFor, Scopes.UsersCreate);

        return group;
    }


    public static RouteGroupBuilder RegisterUserAdminEndpointsById(this RouteGroupBuilder group, string prefix, Func<string, string>? policyFor = null)
    {
        group.MapGet("users/{id}", GetUserById)
            .WithName($"{prefix}GetUserById")
            .RequirePermission(policyFor, Scopes.UsersRead);

        group.MapPost("users/{userId}", UpdateUserHandler)
            .WithName($"{prefix}UpdateUser")
            .RequirePermission(policyFor, Scopes.UsersUpdate);

        group.MapPost("users/{userId}/password", ResetPasswordHandler)
            .WithName($"{prefix}ResetPassword")
            .RequirePermission(policyFor, Scopes.UsersPassword);

        return group;
    }


    public static RouteGroupBuilder RegisterUserAdminEndpointsByEmail(this RouteGroupBuilder group, string prefix, Func<string, string>? policyFor = null)
    {
       
        group.MapGet("users/email/{email}", GetUserByEmail)
            .WithName($"{prefix}GetUserByEmail")
            .RequirePermission(policyFor, Scopes.UsersRead);

        group.MapPost("users/email/{email}", UpdateUserByEmailHandler)
            .WithName($"{prefix}UpdateUserByEmail")
            .RequirePermission(policyFor, Scopes.UsersUpdate);

        group.MapPost("users/email/{email}/password", ResetPasswordByEmailHandler)
            .WithName($"{prefix}ResetPasswordByEmail")
            .RequirePermission(policyFor, Scopes.UsersPassword);

        return group;
    }

    private static RouteHandlerBuilder RequirePermission(this RouteHandlerBuilder builder, Func<string, string>? policyFor, string permission)
        => policyFor == null ? builder : builder.RequireAuthorization(policyFor(permission));

    private static async Task<Results<Ok<UserDto?>, NotFound>> GetUserByEmail(
        string email,
        HttpContext context,
        UserManagementService userManagementService,
        bool returnNullWhenNotFound = false)
    {
        return await userManagementService.GetUserByEmail(email, returnNullWhenNotFound);
    }

    private static async Task<Results<Ok<UserDto?>, NotFound>> GetUserById(
        string id,
        HttpContext context,
        UserManagementService userManagementService,
        bool returnNullWhenNotFound = false)
    {
        return await userManagementService.GetUserById(id, returnNullWhenNotFound);
    }

    private static async Task<Results<Ok<ResultPage<UserDto>>, ForbidHttpResult>> GetUsersHandler(
        HttpContext httpContext,
        UserManagementService userManagementService)
    {
        return await GetUsersHandlerSearch(null, httpContext, userManagementService);
    }

    private static async Task<Results<Ok<ResultPage<UserDto>>, ForbidHttpResult>> GetUsersHandlerSearch(
        [FromBody] UsersFilter? filter,
        HttpContext httpContext,
        UserManagementService userManagementService)
    {
        return await userManagementService.GetUsers(filter);
    }

    private static async Task<Results<Ok<UserDto>, Conflict>> CreateUserHandler(
        [FromBody] CreateUserDto createUserDto,
        HttpContext context,
        UserManagementService userManagementService)
    {
        return await userManagementService.CreateUser(createUserDto);
    }

    private static async Task<Results<Ok<UserDto>, Conflict>> UpdateUserHandler(
        [FromRoute] string userId,
        [FromBody] UpdateUserDto updateUserDto,
        HttpContext context,
        UserManagementService userManagementService)
    {
        return await userManagementService.UpdateUserById(userId, updateUserDto);
    }

    private static async Task<Results<Ok<UserDto>, Conflict>> UpdateUserByEmailHandler(
        [FromRoute] string email,
        [FromBody] UpdateUserDto updateUserDto,
        HttpContext context,
        UserManagementService userManagementService)
    {
        return await userManagementService.UpdateUserByEmail(email, updateUserDto);
    }

    private static async Task<Results<Ok<UserDto>, BadRequest, Conflict, ProblemHttpResult>> ResetPasswordHandler(
        [FromRoute] string userId,
        [FromBody] ResetPasswordDto resetPasswordDto,
        HttpContext context,
        UserManagementService userManagementService)
    {
        return await userManagementService.ResetPasswordById(userId, resetPasswordDto);
    }

    private static async Task<Results<Ok<UserDto>, BadRequest, Conflict, ProblemHttpResult>> ResetPasswordByEmailHandler(
        [FromRoute] string email,
        [FromBody] ResetPasswordDto resetPasswordDto,
        HttpContext context,
        UserManagementService userManagementService)
    {
        return await userManagementService.ResetPasswordByEmail(email, resetPasswordDto);
    }
}

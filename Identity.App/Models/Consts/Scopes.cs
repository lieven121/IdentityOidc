namespace Identity.App.Models.Consts;

public static class Scopes
{
    /// <summary>Full access to the External API (the superset of every permission below).</summary>
    public const string Admin = "admin";

    // Fine-grained External API permissions for machine-to-machine (client credentials) clients.
    public const string UsersRead = "identity:users.read";
    public const string UsersCreate = "identity:users.create";
    public const string UsersUpdate = "identity:users.update";
    public const string UsersPassword = "identity:users.password";
    public const string UsersInvite = "identity:users.invite";
    public const string UsersDeactivate = "identity:users.deactivate";
    public const string RolesAssign = "identity:roles.assign";

    /// <summary>The fine-grained permission scopes (without admin).</summary>
    public static readonly IReadOnlyList<string> Permissions =
    [
        UsersRead,
        UsersCreate,
        UsersUpdate,
        UsersPassword,
        UsersInvite,
        UsersDeactivate,
        RolesAssign,
    ];

    /// <summary>Scopes that grant External API access: admin plus the permissions.</summary>
    public static readonly IReadOnlyList<string> ApiScopes = [Admin, .. Permissions];

    public static bool IsApiScope(string? scope) => scope != null && ApiScopes.Contains(scope, StringComparer.Ordinal);
}

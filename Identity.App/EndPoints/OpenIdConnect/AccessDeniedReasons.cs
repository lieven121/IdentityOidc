namespace Identity.App.EndPoints.OpenIdConnect;

/// <summary>
/// The reason codes of the SPA's access denied page (/access-denied?reason=...), shown when an
/// authorize request is refused. They are part of the URL contract: don't rename them.
/// </summary>
public static class AccessDeniedReasons
{
    /// <summary>The user has none of the application's required roles (which one is not revealed).</summary>
    public const string MissingRole = "missing-role";

    /// <summary>The account is deactivated globally (the session is ended).</summary>
    public const string Deactivated = "deactivated";

    /// <summary>The user is blocked for a requested scope (UserScopeBlock).</summary>
    public const string ScopeBlocked = "scope-blocked";

    /// <summary>The account is locked out after failed sign-in attempts.</summary>
    public const string LockedOut = "locked-out";

    /// <summary>The client_id is not a registered application.</summary>
    public const string UnknownClient = "unknown-client";

    /// <summary>The application may not use this flow (unauthorized_client).</summary>
    public const string InvalidClient = "invalid-client";
}

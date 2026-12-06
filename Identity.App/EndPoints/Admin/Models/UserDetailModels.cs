using Identity.App.EndPoints.Users.Models;

namespace Identity.App.EndPoints.Admin.Models;

/// <summary>Everything the admin user detail page shows about one user (GET users/{userId}/detail).</summary>
public class UserDetailDto
{
    public required UserDto User { get; set; }

    /// <summary>When the user was created (the UserCreated audit event); null when it is older than the audit log.</summary>
    public DateTime? CreatedAt { get; set; }

    /// <summary>The last successful sign-in (audit log); null when none is logged.</summary>
    public DateTime? LastSignInAt { get; set; }

    public string? LastSignInIp { get; set; }

    /// <summary>Set while the user is locked out after failed sign-ins.</summary>
    public DateTimeOffset? LockoutEnd { get; set; }

    public int AccessFailedCount { get; set; }

    public DateTimeOffset? DeactivatedAt { get; set; }

    /// <summary>The user has a password (false for an invited user who hasn't accepted yet).</summary>
    public bool HasPassword { get; set; }

    /// <summary>Declared in configuration (OpenIddict:Users): email, roles and delete are read-only.</summary>
    public bool ConfigManaged { get; set; }

    /// <summary>The signed-in admin: deactivate and delete are refused.</summary>
    public bool IsCurrentUser { get; set; }

    /// <summary>The user must use two-factor authentication (global policy or a role).</summary>
    public bool TwoFactorRequired { get; set; }

    public required TwoFactorStatusDto TwoFactor { get; set; }

    public List<PasskeyDto> Passkeys { get; set; } = [];

    /// <summary>The languages a user can pick (server translation folders).</summary>
    public List<string> Languages { get; set; } = [];
}

/// <summary>An OpenIddict authorization (consent / session grant) of a user for an application.</summary>
public class UserAuthorizationDto
{
    public required string Id { get; set; }
    public string? ApplicationId { get; set; }
    public string? ClientId { get; set; }
    public string? ApplicationName { get; set; }
    public List<string> Scopes { get; set; } = [];
    public DateTimeOffset? CreatedAt { get; set; }

    /// <summary>valid, revoked, ...</summary>
    public string? Status { get; set; }

    /// <summary>permanent or ad-hoc.</summary>
    public string? Type { get; set; }

    /// <summary>The tokens of this authorization that are still valid.</summary>
    public int ActiveTokens { get; set; }
}

/// <summary>The outcome of revoking all sessions of a user.</summary>
public class RevokeSessionsResultDto
{
    public long Tokens { get; set; }
    public long Authorizations { get; set; }
}

public class SetUserLanguageDto
{
    /// <summary>A supported language (nl-BE, fr-BE, en-US), or null/empty for the default.</summary>
    public string? Language { get; set; }
}

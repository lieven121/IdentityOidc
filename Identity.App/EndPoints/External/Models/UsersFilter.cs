using Microsoft.AspNetCore.Mvc;

namespace Identity.App.EndPoints.External.Models;

public class UsersFilter
{
    /// <summary>Matches the email OR the username (case-insensitive, contains).</summary>
    [FromQuery]
    public string? Search { get; set; }

    /// <summary>Only users whose email contains this text.</summary>
    [FromQuery]
    public string Email { get; set; } = string.Empty;

    /// <summary>Only users whose username contains this text.</summary>
    [FromQuery]
    public string Username { get; set; } = string.Empty;

    /// <summary>Only members of this role (exact name).</summary>
    [FromQuery]
    public string? Role { get; set; }

    [FromQuery]
    public UserStatusFilter Status { get; set; } = UserStatusFilter.All;

    [FromQuery]
    public int Page { get; set; } = 0;
    [FromQuery]
    public int PageSize { get; set; } = 10;

    [FromQuery]
    public UserSortField SortBy { get; set; } = UserSortField.Email;
    [FromQuery]
    public bool SortDescending { get; set; } = false;
}

public enum UserStatusFilter
{
    All,
    /// <summary>Not deactivated and not locked out.</summary>
    Active,
    Deactivated,
    /// <summary>Temporarily locked out after failed sign-ins.</summary>
    Locked,
    /// <summary>Not deactivated, email address not confirmed.</summary>
    Unconfirmed,
    /// <summary>Not deactivated, invited but not accepted yet: no password and email not confirmed.</summary>
    PendingInvite,
    /// <summary>Not deactivated, without an authenticator app or a passkey.</summary>
    NoTwoFactor,
}

public enum UserSortField
{
    Email,
    Username,
    EmailConfirmed,
    TwoFactorEnabled,
}

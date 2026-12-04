namespace Identity.App.EndPoints.Identity.Models;

/// <summary>Why an account link could not be used, or why a verified sign-in was refused.</summary>
public class AccountErrorDto
{
    /// <summary>
    /// Stable codes (<see cref="AccountErrors"/>): invalid-link (unknown user, bad or expired
    /// code), password-too-weak, failed; at sign-in (403): deactivated, locked-out.
    /// </summary>
    public List<string> Errors { get; set; } = [];
}

public static class AccountErrors
{
    /// <summary>The account is deactivated. Only returned once the password or passkey is verified.</summary>
    public const string Deactivated = "deactivated";

    /// <summary>The account is locked out. Only returned after a verified passkey sign-in.</summary>
    public const string LockedOut = "locked-out";
}

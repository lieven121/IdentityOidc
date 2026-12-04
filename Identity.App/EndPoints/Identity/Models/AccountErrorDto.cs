namespace Identity.App.EndPoints.Identity.Models;

/// <summary>Why an account link could not be used.</summary>
public class AccountErrorDto
{
    /// <summary>
    /// Stable codes: invalid-link (unknown user, bad or expired code), password-too-weak,
    /// failed.
    /// </summary>
    public List<string> Errors { get; set; } = [];
}

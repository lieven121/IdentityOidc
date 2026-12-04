namespace Identity.App.EndPoints.External.Models;

public class CreateUserDto
{
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    /// <summary>Optional. Leave empty with SendInvite so the user chooses one.</summary>
    public string Password { get; set; } = string.Empty;

    public bool EmailConfirmed { get; set; } = true;

    /// <summary>
    /// Mail the user an invite link to choose a password (accepting it confirms the email). When
    /// false and EmailConfirmed is false, an email confirmation link is mailed instead.
    /// </summary>
    public bool SendInvite { get; set; }
}

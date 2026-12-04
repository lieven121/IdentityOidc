namespace Identity.App.EndPoints.Identity.Models;

/// <summary>Sets a password with the userId and code from a reset or invite link.</summary>
public class SetPasswordWithCodeDto
{
    public string UserId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}

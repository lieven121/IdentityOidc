namespace Identity.App.EndPoints.Identity.Models;

/// <summary>The userId and code from a confirmation link.</summary>
public class ConfirmEmailDto
{
    public string UserId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}

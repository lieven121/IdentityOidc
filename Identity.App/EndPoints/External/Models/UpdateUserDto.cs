namespace Identity.App.EndPoints.External.Models;

public class UpdateUserDto
{
    /// <summary>The new username, or null to keep it.</summary>
    public string? Username { get; set; }

    /// <summary>The new email, or null to keep it. Must be unique.</summary>
    public string? Email { get; set; }

    /// <summary>
    /// Whether the (new) email counts as confirmed, or null to keep the current state. A changed
    /// email is unconfirmed unless this is true.
    /// </summary>
    public bool? EmailConfirmed { get; set; }
}

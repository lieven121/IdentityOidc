namespace Identity.App.EndPoints.Admin.Models;

/// <summary>The user is blocked for this scope; created by a machine-to-machine client.</summary>
public class UserScopeBlockDto
{
    public required string Scope { get; set; }
    public required string ClientId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

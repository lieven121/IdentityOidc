using System.ComponentModel.DataAnnotations;

namespace Identity.App.Data;

/// <summary>
/// A user blocked for one scope: authorization requests for that scope are denied for the user.
/// Created by a machine-to-machine client for a scope it holds itself (ClientId).
/// </summary>
public class UserScopeBlock
{
    [MaxLength(450)]
    public string UserId { get; set; } = null!;

    [MaxLength(200)]
    public string Scope { get; set; } = null!;

    /// <summary>The client that created the block.</summary>
    [MaxLength(100)]
    public string ClientId { get; set; } = null!;

    public DateTimeOffset CreatedAt { get; set; }

    public ApplicationUser User { get; set; } = null!;
}

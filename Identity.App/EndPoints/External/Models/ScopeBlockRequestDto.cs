namespace Identity.App.EndPoints.External.Models;

public class ScopeBlockRequestDto
{
    /// <summary>
    /// Scopes of the calling client to block or unblock the user for; null or empty for all the
    /// client's own scopes (not the standard or API permission scopes).
    /// </summary>
    public List<string>? Scopes { get; set; }
}

namespace Identity.App.EndPoints.External.Models;

public class ScopeBlockResultDto
{
    /// <summary>The scopes that were blocked or unblocked.</summary>
    public List<string> Scopes { get; set; } = [];
}

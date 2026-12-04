namespace Identity.App.EndPoints.Identity.Models;

/// <summary>What the access denied page may show about an application.</summary>
public class ApplicationInfoDto
{
    public required string DisplayName { get; set; }

    /// <summary>Where "back to the application" goes (post-logout page or sign-in origin), if known.</summary>
    public string? Url { get; set; }
}

namespace Identity.App.EndPoints.Admin.Models;

public class BulkRolesDto
{
    public List<string> UserIds { get; set; } = [];

    /// <summary>Roles to add to every user.</summary>
    public List<string> Add { get; set; } = [];

    /// <summary>Roles to remove from every user.</summary>
    public List<string> Remove { get; set; } = [];
}

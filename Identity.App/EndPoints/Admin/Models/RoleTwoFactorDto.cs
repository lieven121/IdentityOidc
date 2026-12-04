namespace Identity.App.EndPoints.Admin.Models;

public class RoleTwoFactorDto
{
    /// <summary>Whether members of the role must use two-factor authentication.</summary>
    public bool Required { get; set; }
}

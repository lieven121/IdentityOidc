namespace Identity.App.EndPoints.Identity.Models;

/// <summary>The password rules in force (ASP.NET Identity PasswordOptions), for the password forms.</summary>
public class PasswordPolicyDto
{
    public int RequiredLength { get; set; }
    public bool RequireDigit { get; set; }
    public bool RequireLowercase { get; set; }
    public bool RequireUppercase { get; set; }
    public bool RequireNonAlphanumeric { get; set; }
    public int RequiredUniqueChars { get; set; }
}

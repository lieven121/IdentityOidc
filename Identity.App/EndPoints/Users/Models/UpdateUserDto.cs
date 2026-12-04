namespace Identity.App.EndPoints.Users.Models;

public class UpdateUserDto
{
    public string? Username { get; set; }

    /// <summary>Preferred language (culture code such as nl-BE); null leaves it unchanged.</summary>
    public string? Language { get; set; }
}

namespace Identity.App.EndPoints.Users.Models
{
    public class UserDto
    {
        public string Id { get; set; }
        public string Username { get; set; }
        public string Email { get; set; }
        public bool EmailConfirmed { get; set; }
        public bool TwoFactorEnabled { get; set; }
        /// <summary>Only set by the current-user endpoints.</summary>
        public bool RequiresTwoFactorSetup { get; set; }
        /// <summary>Locked out after too many failed sign-ins (temporary).</summary>
        public bool LockedOut { get; set; }
        /// <summary>Deactivated by an admin.</summary>
        public bool Deactivated { get; set; }
        /// <summary>Preferred language (culture code such as nl-BE), or null for the default.</summary>
        public string? Language { get; set; }
        public List<string> Roles { get; set; } = [];
    }
}

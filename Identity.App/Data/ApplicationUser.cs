using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace Identity.App.Data
{
    // Add profile data for application users by adding properties to the ApplicationUser class
    public class ApplicationUser : IdentityUser
    {
        /// <summary>
        /// Preferred language (culture code such as nl-BE), one of ServerTranslations.Languages.
        /// Null until the user signs in or picks one; the default language is used meanwhile.
        /// </summary>
        [MaxLength(10)]
        public string? Language { get; set; }

        /// <summary>
        /// Set when an admin deactivated the account: the user can no longer sign in.
        /// </summary>
        public DateTimeOffset? DeactivatedAt { get; set; }
    }

}

using Microsoft.AspNetCore.Identity;

namespace Identity.App.Data
{
    public class ApplicationUser : IdentityUser
    {
        public List<PasskeyCredential> PasskeyCredentials { get; set; } = [];
    }

    public class PasskeyCredential
    {
        public int Id { get; set; }
        public required string UserId { get; set; }
        public required byte[] CredentialId { get; set; }
        public required byte[] PublicKey { get; set; }
        public required byte[] UserHandle { get; set; }
        public uint SignatureCounter { get; set; }
        public required string CredType { get; set; }
        public DateTime RegistrationDate { get; set; }
        public required string AaGuid { get; set; }
        public string? DeviceName { get; set; }
        public ApplicationUser? User { get; set; }
    }

}

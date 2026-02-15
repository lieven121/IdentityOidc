namespace Identity.App.EndPoints.Identity.Models;

public class PasskeyLoginRequest
{
    public required string CredentialIdBase64 { get; set; }
    public required string AuthenticatorDataBase64 { get; set; }
    public required string ClientDataJsonBase64 { get; set; }
    public required string SignatureBase64 { get; set; }
    public required string UserHandleBase64 { get; set; }
}

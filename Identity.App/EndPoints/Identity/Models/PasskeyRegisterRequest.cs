namespace Identity.App.EndPoints.Identity.Models;

public class PasskeyRegisterRequest
{
    public required string AttestationObjectBase64 { get; set; }
    public required string ClientDataJsonBase64 { get; set; }
    public required string CredentialIdBase64 { get; set; }
    public string? DeviceName { get; set; }
}

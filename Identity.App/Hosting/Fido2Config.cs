using System.Security.Cryptography;

namespace Identity.App.Hosting;

public static class Fido2Config
{
    public static IServiceCollection AddPasskeySupport(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(sp =>
        {
            var config = configuration.GetSection("Fido2");
            return new PasskeyConfiguration
            {
                Origin = config["Origin"] ?? "https://localhost:5001",
                RpId = config["RpId"] ?? "localhost",
                RpName = config["RpName"] ?? "Identity Server"
            };
        });

        return services;
    }
}

public class PasskeyConfiguration
{
    public required string Origin { get; set; }
    public required string RpId { get; set; }
    public required string RpName { get; set; }
}

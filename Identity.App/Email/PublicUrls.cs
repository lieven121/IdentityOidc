using Identity.App.Services;
using Identity.App.Services.Settings;
using Microsoft.AspNetCore.WebUtilities;

namespace Identity.App.Email;

/// <summary>
/// Absolute links to the SPA for mails. The base is the mail setting PublicUrl (admin center,
/// default Hosting:PublicUrl), else OpenIddict:Issuer. Only in Development does it fall back to
/// the request's host, because the Host header is client-controlled and a forged one would put an
/// attacker's address in a reset mail.
/// </summary>
[RegisterScoped]
public class PublicUrls(
    SettingsService settings,
    IConfiguration configuration,
    IHostEnvironment environment,
    IHttpContextAccessor httpContextAccessor)
{
    public const string ConfigurationKey = "Hosting:PublicUrl";

    public string BaseUrl
    {
        get
        {
            var configured = settings.Get<MailSettings>().PublicUrl;
            if (string.IsNullOrWhiteSpace(configured))
                configured = configuration["OpenIddict:Issuer"];
            if (!string.IsNullOrWhiteSpace(configured))
                return configured.TrimEnd('/');

            var request = httpContextAccessor.HttpContext?.Request;
            if (environment.IsDevelopment() && request != null)
                return $"{request.Scheme}://{request.Host}{request.PathBase}".TrimEnd('/');

            throw new InvalidOperationException(
                "Set the public URL (admin center > Mail, or Hosting:PublicUrl or OpenIddict:Issuer) to send links by mail.");
        }
    }

    /// <summary>The base URL, or null when it is not configured (and this is not Development).</summary>
    public string? TryGetBaseUrl()
    {
        try
        {
            return BaseUrl;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>An absolute link to an SPA path such as "/reset-password".</summary>
    public string Build(string path, IDictionary<string, string?>? query = null)
    {
        var url = BaseUrl + path;
        return query == null ? url : QueryHelpers.AddQueryString(url, query);
    }
}

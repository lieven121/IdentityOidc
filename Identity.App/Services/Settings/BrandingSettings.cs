using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Identity.App.Services.Settings;

/// <summary>
/// Company branding, editable in the admin center (Settings > Branding): product name, logo,
/// favicon, primary colour, sign-in page text per language and a support address. Public through
/// the anonymous /api/branding endpoints (EndPoints/BrandingEndpoints); also used by the mails.
/// appsettings: the "Branding" section (no images there: without a saved logo the SPA shows its
/// static /images/logo.svg).
/// </summary>
public class BrandingSettings : ISettingsSection<BrandingSettings>
{
    public const string SectionName = "Branding";

    /// <summary>Largest logo or favicon, in bytes.</summary>
    public const int MaxImageBytes = 256 * 1024;

    public static string Key => "Branding";

    /// <summary>The product name in the SPA (title) and the mails. Empty: the mail sender name, else "Identity".</summary>
    public string? ProductName { get; set; }

    /// <summary>The primary colour, "#rrggbb". Empty: the built-in blue.</summary>
    public string? PrimaryColor { get; set; }

    /// <summary>A help or contact address shown on the sign-in and error pages.</summary>
    public string? SupportUrl { get; set; }

    /// <summary>Text shown on the sign-in page, per language (e.g. "nl-BE").</summary>
    public Dictionary<string, string>? SignInTexts { get; set; }

    /// <summary>The logo (PNG, SVG or WebP), base64.</summary>
    public string? LogoData { get; set; }

    public string? LogoContentType { get; set; }

    /// <summary>The favicon (ICO, PNG, SVG or WebP), base64.</summary>
    public string? FaviconData { get; set; }

    public string? FaviconContentType { get; set; }

    [JsonIgnore]
    public bool HasLogo => !string.IsNullOrEmpty(LogoData) && !string.IsNullOrEmpty(LogoContentType);

    [JsonIgnore]
    public bool HasFavicon => !string.IsNullOrEmpty(FaviconData) && !string.IsNullOrEmpty(FaviconContentType);

    // The instance comes from the settings cache, so the hashes are computed once per change.
    private string? _logoETag;
    private string? _faviconETag;

    /// <summary>A strong ETag of the logo (quoted), or null without a logo.</summary>
    [JsonIgnore]
    public string? LogoETag => HasLogo ? _logoETag ??= ETagOf(LogoContentType!, LogoData!) : null;

    [JsonIgnore]
    public string? FaviconETag => HasFavicon ? _faviconETag ??= ETagOf(FaviconContentType!, FaviconData!) : null;

    /// <summary>The product name to show: <see cref="ProductName"/>, else the given fallback.</summary>
    public string ProductNameOr(string fallback) => string.IsNullOrWhiteSpace(ProductName) ? fallback : ProductName;

    public static BrandingSettings FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        var texts = section.GetSection(nameof(SignInTexts)).Get<Dictionary<string, string>>();
        return new BrandingSettings
        {
            ProductName = section[nameof(ProductName)],
            PrimaryColor = section[nameof(PrimaryColor)],
            SupportUrl = section[nameof(SupportUrl)],
            SignInTexts = texts is { Count: > 0 } ? texts : null,
        };
    }

    private static string ETagOf(string contentType, string data)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(contentType + ":" + data));
        return $"\"{Convert.ToHexStringLower(hash.AsSpan(0, 12))}\"";
    }
}

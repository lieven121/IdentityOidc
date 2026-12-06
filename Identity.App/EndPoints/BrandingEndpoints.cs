using Identity.App.Services;
using Identity.App.Services.Settings;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Net.Http.Headers;

namespace Identity.App.EndPoints;

/// <summary>
/// The public, anonymous part of the branding (Services/Settings/BrandingSettings), read by the
/// SPA at start (stores/branding.ts) and by the mails: /api/branding and the images
/// /api/branding/logo and /api/branding/favicon (ETag, ?v= for long caching).
/// </summary>
public static class BrandingEndpoints
{
    /// <summary>Served with every image: an SVG can't run scripts or load anything, even when opened directly.</summary>
    public const string ImageContentSecurityPolicy =
        "default-src 'none'; style-src 'unsafe-inline'; img-src data:; frame-ancestors 'none'; sandbox";

    public static IEndpointRouteBuilder MapBrandingEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("branding")
            .WithTags("Branding")
            .AllowAnonymous();

        group.MapGet("", GetBrandingHandler)
            .WithName("GetBranding");

        group.MapGet("logo", LogoHandler)
            .WithName("GetBrandingLogo")
            .ExcludeFromDescription();

        group.MapGet("favicon", FaviconHandler)
            .WithName("GetBrandingFavicon")
            .ExcludeFromDescription();

        return app;
    }

    /// <summary>The path of the logo with its version, e.g. /api/branding/logo?v=abc; null without a logo.</summary>
    public static string? LogoPath(BrandingSettings branding)
        => branding.LogoETag is { } etag ? $"/api/branding/logo?v={etag.Trim('"')}" : null;

    public static string? FaviconPath(BrandingSettings branding)
        => branding.FaviconETag is { } etag ? $"/api/branding/favicon?v={etag.Trim('"')}" : null;

    private static async Task<Ok<PublicBrandingDto>> GetBrandingHandler(SettingsService settings, CancellationToken cancellationToken)
    {
        var branding = await settings.GetAsync<BrandingSettings>(cancellationToken);
        var mail = await settings.GetAsync<MailSettings>(cancellationToken);
        return TypedResults.Ok(new PublicBrandingDto
        {
            ProductName = branding.ProductNameOr(mail.ProductName),
            PrimaryColor = branding.PrimaryColor,
            SupportUrl = branding.SupportUrl,
            SignInTexts = branding.SignInTexts ?? [],
            LogoUrl = LogoPath(branding),
            FaviconUrl = FaviconPath(branding),
        });
    }

    private static async Task<IResult> LogoHandler(HttpContext httpContext, SettingsService settings, CancellationToken cancellationToken)
    {
        var branding = await settings.GetAsync<BrandingSettings>(cancellationToken);
        return Image(httpContext, branding.LogoData, branding.LogoContentType, branding.LogoETag);
    }

    private static async Task<IResult> FaviconHandler(HttpContext httpContext, SettingsService settings, CancellationToken cancellationToken)
    {
        var branding = await settings.GetAsync<BrandingSettings>(cancellationToken);
        return Image(httpContext, branding.FaviconData, branding.FaviconContentType, branding.FaviconETag);
    }

    private static IResult Image(HttpContext httpContext, string? data, string? contentType, string? etag)
    {
        if (data == null || contentType == null || etag == null)
            return TypedResults.NotFound();

        var headers = httpContext.Response.Headers;
        headers[HeaderNames.ETag] = etag;
        headers[HeaderNames.ContentSecurityPolicy] = ImageContentSecurityPolicy;
        headers[HeaderNames.XContentTypeOptions] = "nosniff";
        // A versioned URL (?v=) never changes; the plain URL is revalidated with the ETag.
        var version = httpContext.Request.Query["v"].ToString();
        headers[HeaderNames.CacheControl] = version.Length > 0 && $"\"{version}\"" == etag
            ? "public, max-age=31536000, immutable"
            : "public, no-cache";

        var ifNoneMatch = httpContext.Request.Headers.IfNoneMatch.ToString();
        if (ifNoneMatch.Length > 0 && ifNoneMatch.Split(',').Any(t => t.Trim() == etag || t.Trim() == "*"))
            return TypedResults.StatusCode(StatusCodes.Status304NotModified);

        return TypedResults.File(Convert.FromBase64String(data), contentType);
    }
}

/// <summary>The public branding: everything the sign-in page needs, nothing secret.</summary>
public class PublicBrandingDto
{
    public required string ProductName { get; set; }

    /// <summary>"#rrggbb", or null for the built-in colour.</summary>
    public string? PrimaryColor { get; set; }

    public string? SupportUrl { get; set; }

    /// <summary>Sign-in page text per language ("nl-BE": "...").</summary>
    public required Dictionary<string, string> SignInTexts { get; set; }

    /// <summary>Relative URL of the logo, null when none is set (use the built-in one).</summary>
    public string? LogoUrl { get; set; }

    public string? FaviconUrl { get; set; }
}

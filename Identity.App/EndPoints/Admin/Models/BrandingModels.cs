namespace Identity.App.EndPoints.Admin.Models;

/// <summary>The branding (admin center, Settings > Branding).</summary>
public class BrandingSettingsDto
{
    public string? ProductName { get; set; }
    public string? PrimaryColor { get; set; }
    public string? SupportUrl { get; set; }
    public required Dictionary<string, string> SignInTexts { get; set; }

    /// <summary>The product name shown now (ProductName, else the mail sender name, else Identity).</summary>
    public required string EffectiveProductName { get; set; }

    /// <summary>Relative URL of the saved logo; null: the built-in logo is shown.</summary>
    public string? LogoUrl { get; set; }
    public string? LogoContentType { get; set; }
    public string? FaviconUrl { get; set; }
    public string? FaviconContentType { get; set; }

    /// <summary>The appsettings values (Branding section).</summary>
    public required BrandingDefaultsDto Defaults { get; set; }

    /// <summary>The fields (camelCase names) saved in the admin center.</summary>
    public required List<string> Overridden { get; set; }

    /// <summary>The languages a sign-in text can be given for.</summary>
    public required List<string> Languages { get; set; }

    /// <summary>The largest logo or favicon, in bytes.</summary>
    public int MaxImageBytes { get; set; }

    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
}

public class BrandingDefaultsDto
{
    public string? ProductName { get; set; }
    public string? PrimaryColor { get; set; }
    public string? SupportUrl { get; set; }
    public required Dictionary<string, string> SignInTexts { get; set; }
}

/// <summary>Body of PUT settings/branding (the images have their own endpoints).</summary>
public class SaveBrandingDto
{
    public string? ProductName { get; set; }

    /// <summary>"#rrggbb", or empty for the built-in colour.</summary>
    public string? PrimaryColor { get; set; }

    public string? SupportUrl { get; set; }

    /// <summary>Per language; empty texts are dropped.</summary>
    public Dictionary<string, string>? SignInTexts { get; set; }
}

/// <summary>Body of PUT settings/branding/{logo|favicon}: the file, base64. The type is detected from the content.</summary>
public class BrandingImageDto
{
    public required string Data { get; set; }
}

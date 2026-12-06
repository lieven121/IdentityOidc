using System.Net.Mail;
using Identity.App.Email;
using Identity.App.EndPoints.Admin.Models;
using Identity.App.Services;
using Identity.App.Services.Logging;
using Identity.App.Services.Settings;
using Microsoft.AspNetCore.Http.HttpResults;
using MailKit.Security;
using Microsoft.AspNetCore.Mvc;

namespace Identity.App.EndPoints.Admin;

/// <summary>
/// Admin center settings (Services/SettingsService). One GET/PUT pair per section:
/// settings/{section}. Never return a secret; report whether it is set instead.
/// </summary>
public static class AdminSettingsEndpoints
{
    /// <summary>Mapped on the Admin group (AdminEndpoints), which requires the Admin role.</summary>
    public static RouteGroupBuilder MapAdminSettingsEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("settings/logs", GetLogSettingsHandler)
            .WithName("Admin/GetLogSettings");

        group.MapPut("settings/logs", SaveLogSettingsHandler)
            .WithName("Admin/SaveLogSettings");

        group.MapGet("settings/mail", GetMailSettingsHandler)
            .WithName("Admin/GetMailSettings");

        group.MapPut("settings/mail", SaveMailSettingsHandler)
            .WithName("Admin/SaveMailSettings");

        group.MapDelete("settings/mail", ResetMailSettingsHandler)
            .WithName("Admin/ResetMailSettings");

        group.MapPost("settings/mail/test", SendTestMailHandler)
            .WithName("Admin/SendTestMail");

        group.MapGet("settings/mail/preview/{template}", PreviewMailHandler)
            .WithName("Admin/PreviewMail");

        group.MapGet("settings/security-policies", GetSecurityPoliciesHandler)
            .WithName("Admin/GetSecurityPolicies");

        group.MapPut("settings/security-policies", SaveSecurityPoliciesHandler)
            .WithName("Admin/SaveSecurityPolicies");

        group.MapDelete("settings/security-policies", ResetSecurityPoliciesHandler)
            .WithName("Admin/ResetSecurityPolicies");

        group.MapGet("settings/branding", GetBrandingSettingsHandler)
            .WithName("Admin/GetBrandingSettings");

        group.MapPut("settings/branding", SaveBrandingSettingsHandler)
            .WithName("Admin/SaveBrandingSettings");

        group.MapDelete("settings/branding", ResetBrandingSettingsHandler)
            .WithName("Admin/ResetBrandingSettings");

        // {image}: logo or favicon.
        group.MapPut("settings/branding/{image}", SaveBrandingImageHandler)
            .WithName("Admin/SaveBrandingImage");

        group.MapDelete("settings/branding/{image}", RemoveBrandingImageHandler)
            .WithName("Admin/RemoveBrandingImage");

        return group;
    }

    private static async Task<Ok<LogSettingsDto>> GetLogSettingsHandler(
        SettingsService settings,
        InMemoryLogStore store,
        CancellationToken cancellationToken)
        => TypedResults.Ok(ToDto(await settings.GetSnapshotAsync<LogSettings>(cancellationToken), store));

    private static async Task<Results<Ok<LogSettingsDto>, BadRequest<string>>> SaveLogSettingsHandler(
        [FromBody] SaveLogSettingsDto dto,
        SettingsService settings,
        InMemoryLogStore store,
        ApiMessages messages,
        CancellationToken cancellationToken)
    {
        if (dto.RetentionDays is < 1 or > LogSettings.MaxRetentionDays)
            return TypedResults.BadRequest(messages.Get("settings.logs.retention-range", 1, LogSettings.MaxRetentionDays));
        if (!Enum.IsDefined(dto.AppLogMinimumLevel) || dto.AppLogMinimumLevel == LogLevel.None)
            return TypedResults.BadRequest(messages.Get("settings.logs.invalid-level"));

        await settings.SetAsync(new LogSettings
        {
            RetentionDays = dto.RetentionDays,
            AppLogMinimumLevel = dto.AppLogMinimumLevel,
        }, cancellationToken);
        return TypedResults.Ok(ToDto(await settings.GetSnapshotAsync<LogSettings>(cancellationToken), store));
    }

    private static LogSettingsDto ToDto(SettingsSnapshot<LogSettings> snapshot, InMemoryLogStore store) => new()
    {
        RetentionDays = snapshot.Effective.RetentionDays,
        AppLogMinimumLevel = snapshot.Effective.AppLogMinimumLevel,
        DefaultRetentionDays = snapshot.Defaults.RetentionDays,
        DefaultAppLogMinimumLevel = snapshot.Defaults.AppLogMinimumLevel,
        AppLogCapacity = store.Capacity,
        UpdatedAt = Utc(snapshot.UpdatedAt),
    };

    // Mail

    private static async Task<Ok<MailSettingsDto>> GetMailSettingsHandler(
        SettingsService settings,
        PublicUrls urls,
        MailStatus status,
        ServerTranslations translations,
        CancellationToken cancellationToken)
        => TypedResults.Ok(ToDto(await settings.GetSnapshotAsync<MailSettings>(cancellationToken), urls, status, translations));

    private static async Task<Results<Ok<MailSettingsDto>, BadRequest<string>>> SaveMailSettingsHandler(
        [FromBody] SaveMailSettingsDto dto,
        SettingsService settings,
        PublicUrls urls,
        MailStatus status,
        ServerTranslations translations,
        ApiMessages messages,
        CancellationToken cancellationToken)
    {
        var current = await settings.GetAsync<MailSettings>(cancellationToken);
        if (ToMailSettings(dto, current, messages, out var values) is { } error)
            return TypedResults.BadRequest(error);

        await settings.SetAsync(values, cancellationToken);
        return TypedResults.Ok(ToDto(await settings.GetSnapshotAsync<MailSettings>(cancellationToken), urls, status, translations));
    }

    private static async Task<Ok<MailSettingsDto>> ResetMailSettingsHandler(
        SettingsService settings,
        PublicUrls urls,
        MailStatus status,
        ServerTranslations translations,
        CancellationToken cancellationToken)
    {
        await settings.ResetAsync<MailSettings>(cancellationToken);
        return TypedResults.Ok(ToDto(await settings.GetSnapshotAsync<MailSettings>(cancellationToken), urls, status, translations));
    }

    private static async Task<Results<Ok<TestMailResultDto>, BadRequest<string>>> SendTestMailHandler(
        [FromBody] SendTestMailDto dto,
        SettingsService settings,
        EmailService emailService,
        ServerTranslations translations,
        SecurityAudit audit,
        ApiMessages messages,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var to = dto.To?.Trim();
        if (string.IsNullOrEmpty(to) || !MailAddress.TryCreate(to, out _))
            return TypedResults.BadRequest(messages.Get("settings.mail.invalid-recipient"));

        var snapshot = await settings.GetSnapshotAsync<MailSettings>(cancellationToken);
        var values = snapshot.Effective;
        if (dto.Settings != null)
        {
            if (ToMailSettings(dto.Settings, values, messages, out var posted) is { } error)
                return TypedResults.BadRequest(error);
            // Null: the password in use now; empty: the appsettings password (as saving would do).
            posted.SmtpPassword = dto.Settings.SmtpPassword switch
            {
                null => values.SmtpPassword,
                "" => snapshot.Defaults.SmtpPassword,
                var password => password,
            };
            values = posted;
        }

        var culture = translations.ResolveRequestLanguage(httpContext) ?? ServerTranslations.DefaultLanguage;
        var failure = await emailService.SendTestAsync(values, to, culture, cancellationToken);
        audit.Log(SecurityEvent.TestMailSent, success: failure == null, userEmail: to,
            detail: failure == null ? $"host={values.SmtpHost}" : $"host={values.SmtpHost} error={failure}");
        return TypedResults.Ok(new TestMailResultDto { Success = failure == null, Error = failure });
    }

    private static async Task<Results<Ok<MailPreviewDto>, NotFound>> PreviewMailHandler(
        [FromRoute] string template,
        [FromQuery] string? lang,
        EmailService emailService,
        ServerTranslations translations,
        HttpContext httpContext)
    {
        if (!EmailService.Templates.ContainsKey(template))
            return TypedResults.NotFound();
        var language = translations.ResolveLanguage(lang)
            ?? translations.ResolveRequestLanguage(httpContext)
            ?? ServerTranslations.DefaultLanguage;
        var mail = await emailService.RenderPreviewAsync(template, language);
        return TypedResults.Ok(new MailPreviewDto
        {
            Template = template,
            Language = language,
            Subject = mail.Subject,
            Html = mail.Html,
        });
    }

    /// <summary>Validates and normalizes posted mail settings; returns the error message, or null when valid.</summary>
    private static string? ToMailSettings(SaveMailSettingsDto dto, MailSettings current, ApiMessages messages, out MailSettings values)
    {
        values = new MailSettings
        {
            SmtpHost = Clean(dto.SmtpHost),
            SmtpPort = dto.SmtpPort,
            SmtpUsername = Clean(dto.SmtpUsername),
            SmtpPassword = dto.SmtpPassword,
            SmtpSecurity = dto.SmtpSecurity?.Trim() ?? "Auto",
            From = Clean(dto.From),
            FromName = Clean(dto.FromName),
            PublicUrl = Clean(dto.PublicUrl)?.TrimEnd('/'),
        };

        if (values.SmtpHost is { } host && (host.Length > 255 || host.Any(char.IsWhiteSpace)))
            return messages.Get("settings.mail.invalid-host");
        if (values.SmtpPort is < 1 or > 65535)
            return messages.Get("settings.mail.port-range");
        if (int.TryParse(values.SmtpSecurity, out _) ||
            !Enum.TryParse<SecureSocketOptions>(values.SmtpSecurity, ignoreCase: true, out var security))
            return messages.Get("settings.mail.invalid-security");
        values.SmtpSecurity = security.ToString();
        if (values.From != null && !MailAddress.TryCreate(values.From, out _))
            return messages.Get("settings.mail.invalid-from");
        if (values.FromName is { Length: > 100 })
            return messages.Get("settings.mail.invalid-from-name");
        if (values.PublicUrl != null &&
            (!Uri.TryCreate(values.PublicUrl, UriKind.Absolute, out var url) || url.Scheme is not ("https" or "http") ||
             !string.IsNullOrEmpty(url.Query) || !string.IsNullOrEmpty(url.Fragment)))
            return messages.Get("settings.mail.invalid-public-url");
        return null;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static MailSettingsDto ToDto(
        SettingsSnapshot<MailSettings> snapshot, PublicUrls urls, MailStatus status, ServerTranslations translations)
    {
        var effective = snapshot.Effective;
        var defaults = snapshot.Defaults;
        return new MailSettingsDto
        {
            SmtpHost = effective.SmtpHost,
            SmtpPort = effective.SmtpPort,
            SmtpUsername = effective.SmtpUsername,
            HasPassword = !string.IsNullOrEmpty(effective.SmtpPassword),
            SmtpSecurity = effective.SmtpSecurity,
            From = effective.From,
            FromName = effective.FromName,
            PublicUrl = effective.PublicUrl,
            IsSmtpConfigured = effective.IsSmtpConfigured,
            SenderAddress = effective.SenderAddress,
            EffectivePublicUrl = urls.TryGetBaseUrl(),
            Defaults = new MailSettingsDefaultsDto
            {
                SmtpHost = defaults.SmtpHost,
                SmtpPort = defaults.SmtpPort,
                SmtpUsername = defaults.SmtpUsername,
                HasPassword = !string.IsNullOrEmpty(defaults.SmtpPassword),
                SmtpSecurity = defaults.SmtpSecurity,
                From = defaults.From,
                FromName = defaults.FromName,
                PublicUrl = defaults.PublicUrl,
            },
            Overridden = [.. snapshot.OverriddenKeys.Order()],
            Templates = [.. EmailService.Templates.Keys.Where(k => k != "test")],
            Languages = [.. translations.Languages],
            LastSentAt = status.LastSentAt,
            LastFailedAt = status.LastFailedAt,
            LastError = status.LastError,
            UpdatedAt = Utc(snapshot.UpdatedAt),
            UpdatedBy = snapshot.UpdatedBy,
        };
    }

    // Security policies

    private static async Task<Ok<SecurityPoliciesDto>> GetSecurityPoliciesHandler(
        SettingsService settings,
        ConfigEntries configEntries,
        CancellationToken cancellationToken)
        => TypedResults.Ok(ToDto(await settings.GetSnapshotAsync<SecurityPolicySettings>(cancellationToken), configEntries));

    private static async Task<Results<Ok<SecurityPoliciesDto>, BadRequest<string>>> SaveSecurityPoliciesHandler(
        [FromBody] SecurityPolicyValuesDto dto,
        SettingsService settings,
        ConfigEntries configEntries,
        ApiMessages messages,
        CancellationToken cancellationToken)
    {
        if (ValidateSecurityPolicies(dto, messages) is { } error)
            return TypedResults.BadRequest(error);

        await settings.SetAsync(dto.ToSettings(), cancellationToken);
        return TypedResults.Ok(ToDto(await settings.GetSnapshotAsync<SecurityPolicySettings>(cancellationToken), configEntries));
    }

    private static async Task<Ok<SecurityPoliciesDto>> ResetSecurityPoliciesHandler(
        SettingsService settings,
        ConfigEntries configEntries,
        CancellationToken cancellationToken)
    {
        await settings.ResetAsync<SecurityPolicySettings>(cancellationToken);
        return TypedResults.Ok(ToDto(await settings.GetSnapshotAsync<SecurityPolicySettings>(cancellationToken), configEntries));
    }

    private static string? ValidateSecurityPolicies(SecurityPolicyValuesDto dto, ApiMessages messages)
    {
        string Range(string field, int min, int max) => messages.Get("settings.security.range", messages.Get($"settings.security.field.{field}"), min, max);

        if (dto.PasswordRequiredLength is < SecurityPolicySettings.MinPasswordLength or > SecurityPolicySettings.MaxPasswordLength)
            return Range("password-length", SecurityPolicySettings.MinPasswordLength, SecurityPolicySettings.MaxPasswordLength);
        if (dto.PasswordRequiredUniqueChars < 1 || dto.PasswordRequiredUniqueChars > dto.PasswordRequiredLength)
            return Range("unique-chars", 1, dto.PasswordRequiredLength);
        if (dto.LockoutMaxFailedAttempts is < 1 or > SecurityPolicySettings.MaxLockoutAttempts)
            return Range("lockout-attempts", 1, SecurityPolicySettings.MaxLockoutAttempts);
        if (dto.LockoutMinutes is < 1 or > SecurityPolicySettings.MaxLockoutMinutes)
            return Range("lockout-minutes", 1, SecurityPolicySettings.MaxLockoutMinutes);
        if (dto.AccessTokenLifetimeMinutes is < SecurityPolicySettings.MinTokenMinutes or > SecurityPolicySettings.MaxAccessTokenMinutes)
            return Range("access-token", SecurityPolicySettings.MinTokenMinutes, SecurityPolicySettings.MaxAccessTokenMinutes);
        if (dto.IdentityTokenLifetimeMinutes is < SecurityPolicySettings.MinTokenMinutes or > SecurityPolicySettings.MaxIdentityTokenMinutes)
            return Range("identity-token", SecurityPolicySettings.MinTokenMinutes, SecurityPolicySettings.MaxIdentityTokenMinutes);
        if (dto.RefreshTokenLifetimeDays is < 1 or > SecurityPolicySettings.MaxRefreshTokenDays)
            return Range("refresh-token", 1, SecurityPolicySettings.MaxRefreshTokenDays);
        if (dto.InviteLifetimeDays is < 1 or > SecurityPolicySettings.MaxInviteDays)
            return Range("invite", 1, SecurityPolicySettings.MaxInviteDays);
        return null;
    }

    private static SecurityPoliciesDto ToDto(SettingsSnapshot<SecurityPolicySettings> snapshot, ConfigEntries configEntries) => new()
    {
        Values = SecurityPolicyValuesDto.From(snapshot.Effective),
        Defaults = SecurityPolicyValuesDto.From(snapshot.Defaults),
        Overridden = [.. snapshot.OverriddenKeys.Order()],
        ConfigTwoFactorRoles = [.. configEntries.EnforceTwoFactorRoles],
        UpdatedAt = Utc(snapshot.UpdatedAt),
        UpdatedBy = snapshot.UpdatedBy,
    };

    // Branding

    private static readonly System.Text.RegularExpressions.Regex HexColor = new("^#[0-9a-fA-F]{6}$");

    private static async Task<Ok<BrandingSettingsDto>> GetBrandingSettingsHandler(
        SettingsService settings,
        ServerTranslations translations,
        CancellationToken cancellationToken)
        => TypedResults.Ok(await BrandingDtoAsync(settings, translations, cancellationToken));

    private static async Task<Results<Ok<BrandingSettingsDto>, BadRequest<string>>> SaveBrandingSettingsHandler(
        [FromBody] SaveBrandingDto dto,
        SettingsService settings,
        ServerTranslations translations,
        ApiMessages messages,
        CancellationToken cancellationToken)
    {
        var values = await settings.GetAsync<BrandingSettings>(cancellationToken);
        var next = Copy(values);
        next.ProductName = Clean(dto.ProductName);
        next.PrimaryColor = Clean(dto.PrimaryColor)?.ToLowerInvariant();
        next.SupportUrl = Clean(dto.SupportUrl);
        next.SignInTexts = dto.SignInTexts?
            .Where(t => !string.IsNullOrWhiteSpace(t.Value))
            .ToDictionary(t => t.Key, t => t.Value.Trim());
        if (next.SignInTexts is { Count: 0 })
            next.SignInTexts = null;

        if (next.ProductName is { Length: > 60 })
            return TypedResults.BadRequest(messages.Get("settings.branding.product-name-length", 60));
        if (next.PrimaryColor != null && !HexColor.IsMatch(next.PrimaryColor))
            return TypedResults.BadRequest(messages.Get("settings.branding.invalid-color"));
        if (next.SupportUrl != null &&
            (!Uri.TryCreate(next.SupportUrl, UriKind.Absolute, out var url) || url.Scheme is not ("https" or "http" or "mailto")))
            return TypedResults.BadRequest(messages.Get("settings.branding.invalid-support-url"));
        if (next.SignInTexts != null)
        {
            if (next.SignInTexts.Keys.FirstOrDefault(l => !translations.Languages.Contains(l)) is { } unknown)
                return TypedResults.BadRequest(messages.Get("settings.branding.unknown-language", unknown));
            if (next.SignInTexts.Values.Any(t => t.Length > 500))
                return TypedResults.BadRequest(messages.Get("settings.branding.sign-in-text-length", 500));
        }

        await settings.SetAsync(next, cancellationToken);
        return TypedResults.Ok(await BrandingDtoAsync(settings, translations, cancellationToken));
    }

    private static async Task<Ok<BrandingSettingsDto>> ResetBrandingSettingsHandler(
        SettingsService settings,
        ServerTranslations translations,
        CancellationToken cancellationToken)
    {
        await settings.ResetAsync<BrandingSettings>(cancellationToken);
        return TypedResults.Ok(await BrandingDtoAsync(settings, translations, cancellationToken));
    }

    private static async Task<Results<Ok<BrandingSettingsDto>, BadRequest<string>, NotFound>> SaveBrandingImageHandler(
        [FromRoute] string image,
        [FromBody] BrandingImageDto dto,
        SettingsService settings,
        ServerTranslations translations,
        ApiMessages messages,
        CancellationToken cancellationToken)
    {
        if (image is not ("logo" or "favicon"))
            return TypedResults.NotFound();

        byte[] bytes;
        try
        {
            var data = dto.Data ?? "";
            // Accept a data URL as well as plain base64.
            var comma = data.StartsWith("data:", StringComparison.Ordinal) ? data.IndexOf(',') : -1;
            bytes = Convert.FromBase64String(comma >= 0 ? data[(comma + 1)..] : data);
        }
        catch (FormatException)
        {
            return TypedResults.BadRequest(messages.Get("settings.branding.invalid-image"));
        }
        if (bytes.Length == 0 || bytes.Length > BrandingSettings.MaxImageBytes)
            return TypedResults.BadRequest(messages.Get("settings.branding.image-size", BrandingSettings.MaxImageBytes / 1024));
        if (BrandingImages.Detect(bytes, allowIco: image == "favicon") is not { } contentType)
            return TypedResults.BadRequest(messages.Get(image == "favicon"
                ? "settings.branding.invalid-favicon"
                : "settings.branding.invalid-image"));

        var next = Copy(await settings.GetAsync<BrandingSettings>(cancellationToken));
        if (image == "logo")
        {
            next.LogoData = Convert.ToBase64String(bytes);
            next.LogoContentType = contentType;
        }
        else
        {
            next.FaviconData = Convert.ToBase64String(bytes);
            next.FaviconContentType = contentType;
        }
        await settings.SetAsync(next, cancellationToken);
        return TypedResults.Ok(await BrandingDtoAsync(settings, translations, cancellationToken));
    }

    private static async Task<Results<Ok<BrandingSettingsDto>, NotFound>> RemoveBrandingImageHandler(
        [FromRoute] string image,
        SettingsService settings,
        ServerTranslations translations,
        CancellationToken cancellationToken)
    {
        if (image is not ("logo" or "favicon"))
            return TypedResults.NotFound();

        var next = Copy(await settings.GetAsync<BrandingSettings>(cancellationToken));
        if (image == "logo")
            (next.LogoData, next.LogoContentType) = (null, null);
        else
            (next.FaviconData, next.FaviconContentType) = (null, null);
        await settings.SetAsync(next, cancellationToken);
        return TypedResults.Ok(await BrandingDtoAsync(settings, translations, cancellationToken));
    }

    /// <summary>A copy to modify: the effective instance is shared through the settings cache.</summary>
    private static BrandingSettings Copy(BrandingSettings values) => new()
    {
        ProductName = values.ProductName,
        PrimaryColor = values.PrimaryColor,
        SupportUrl = values.SupportUrl,
        SignInTexts = values.SignInTexts == null ? null : new Dictionary<string, string>(values.SignInTexts),
        LogoData = values.LogoData,
        LogoContentType = values.LogoContentType,
        FaviconData = values.FaviconData,
        FaviconContentType = values.FaviconContentType,
    };

    private static async Task<BrandingSettingsDto> BrandingDtoAsync(
        SettingsService settings, ServerTranslations translations, CancellationToken cancellationToken)
    {
        var snapshot = await settings.GetSnapshotAsync<BrandingSettings>(cancellationToken);
        var mail = await settings.GetAsync<MailSettings>(cancellationToken);
        var effective = snapshot.Effective;
        return new BrandingSettingsDto
        {
            ProductName = effective.ProductName,
            PrimaryColor = effective.PrimaryColor,
            SupportUrl = effective.SupportUrl,
            SignInTexts = effective.SignInTexts ?? [],
            EffectiveProductName = effective.ProductNameOr(mail.ProductName),
            LogoUrl = BrandingEndpoints.LogoPath(effective),
            LogoContentType = effective.HasLogo ? effective.LogoContentType : null,
            FaviconUrl = BrandingEndpoints.FaviconPath(effective),
            FaviconContentType = effective.HasFavicon ? effective.FaviconContentType : null,
            Defaults = new BrandingDefaultsDto
            {
                ProductName = snapshot.Defaults.ProductName,
                PrimaryColor = snapshot.Defaults.PrimaryColor,
                SupportUrl = snapshot.Defaults.SupportUrl,
                SignInTexts = snapshot.Defaults.SignInTexts ?? [],
            },
            Overridden = [.. snapshot.OverriddenKeys.Order()],
            Languages = [.. translations.Languages],
            MaxImageBytes = BrandingSettings.MaxImageBytes,
            UpdatedAt = Utc(snapshot.UpdatedAt),
            UpdatedBy = snapshot.UpdatedBy,
        };
    }

    private static DateTime? Utc(DateTime? value) => value is { } v ? DateTime.SpecifyKind(v, DateTimeKind.Utc) : null;
}

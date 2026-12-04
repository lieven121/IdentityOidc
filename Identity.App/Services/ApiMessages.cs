namespace Identity.App.Services;

/// <summary>
/// API error texts (Translations/server/{language}/messages.json) in the language of the current
/// request (Accept-Language, which the SPA sets to the UI language), else the default language.
/// </summary>
[RegisterScoped]
public class ApiMessages(ServerTranslations translations, IHttpContextAccessor httpContextAccessor)
{
    public const string Namespace = "messages";

    public string Get(string key, params object?[] args)
        => translations.Get(Namespace, key, translations.ResolveRequestLanguage(httpContextAccessor.HttpContext), args);
}

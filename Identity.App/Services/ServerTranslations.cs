using System.Collections.Frozen;
using System.Globalization;
using System.Text.Json;
using Identity.App.Data;

namespace Identity.App.Services;

/// <summary>
/// Texts of the backend (mails, API messages), from Translations/server/{language}/{namespace}.json
/// (repo root), embedded in the assembly. Each file is a flat object { "key": "text" }; arguments use
/// .NET composite format ({0}). Namespaces never share a name with a client namespace
/// (npm run i18n:check enforces it). See .github/skills/i18n/SKILL.md.
/// </summary>
[RegisterSingleton]
public class ServerTranslations
{
    /// <summary>Must match defaultTranslationLanguage in Identity.Client/vite/translations-core.ts.</summary>
    public const string DefaultLanguage = "nl-BE";

    internal const string ResourcePrefix = "Translations/server/";

    // language -> namespace -> key -> text
    private readonly FrozenDictionary<string, FrozenDictionary<string, FrozenDictionary<string, string>>> _texts;

    public ServerTranslations()
    {
        var assembly = typeof(ServerTranslations).Assembly;
        var texts = new Dictionary<string, Dictionary<string, FrozenDictionary<string, string>>>(StringComparer.OrdinalIgnoreCase);
        foreach (var resource in assembly.GetManifestResourceNames())
        {
            // Translations/server/{language}/{namespace}.json (RecursiveDir uses \ on Windows)
            var name = resource.Replace('\\', '/');
            if (!name.StartsWith(ResourcePrefix, StringComparison.Ordinal) || !name.EndsWith(".json", StringComparison.Ordinal))
                continue;
            var parts = name[ResourcePrefix.Length..^".json".Length].Split('/');
            if (parts.Length != 2)
                continue;

            using var stream = assembly.GetManifestResourceStream(resource)!;
            var values = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)
                ?? throw new InvalidOperationException($"{name}: expected a JSON object {{ \"key\": \"text\" }}");

            if (!texts.TryGetValue(parts[0], out var namespaces))
                texts[parts[0]] = namespaces = new(StringComparer.Ordinal);
            namespaces[parts[1]] = values.ToFrozenDictionary(StringComparer.Ordinal);
        }

        _texts = texts.ToFrozenDictionary(
            l => l.Key,
            l => l.Value.ToFrozenDictionary(StringComparer.Ordinal),
            StringComparer.OrdinalIgnoreCase);
        Languages = [.. _texts.Keys.Order(StringComparer.Ordinal)];
    }

    /// <summary>The server language folders.</summary>
    public IReadOnlyList<string> Languages { get; }

    /// <summary>
    /// The text for a key in the given language; falls back to the default language, then to
    /// "{ns}:{key}". The culture is resolved like <see cref="ResolveLanguage"/> (null = default).
    /// </summary>
    public string Get(string ns, string key, string? culture = null, params object?[] args)
    {
        var language = ResolveLanguage(culture) ?? DefaultLanguage;
        var text = Find(language, ns, key) ?? Find(DefaultLanguage, ns, key);
        if (text is null)
            return $"{ns}:{key}";
        return args.Length == 0 ? text : string.Format(CultureInfo.GetCultureInfo(language), text, args);
    }

    private string? Find(string language, string ns, string key)
        => _texts.TryGetValue(language, out var namespaces) &&
           namespaces.TryGetValue(ns, out var keys) &&
           keys.TryGetValue(key, out var text)
            ? text
            : null;

    /// <summary>
    /// The supported language for a culture code: an exact match (case-insensitive), else the first
    /// language with the same two-letter language (fr-FR -> fr-BE, en -> en-US). Null when none.
    /// </summary>
    public string? ResolveLanguage(string? culture)
    {
        if (string.IsNullOrWhiteSpace(culture))
            return null;
        culture = culture.Trim();

        var exact = Languages.FirstOrDefault(l => string.Equals(l, culture, StringComparison.OrdinalIgnoreCase));
        if (exact != null)
            return exact;

        var dash = culture.IndexOf('-');
        var neutral = dash < 0 ? culture : culture[..dash];
        return Languages.FirstOrDefault(l => l.StartsWith(neutral + "-", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The best supported language from the request's Accept-Language header, or null.</summary>
    public string? ResolveRequestLanguage(HttpContext? httpContext)
    {
        var acceptLanguage = httpContext?.Request.GetTypedHeaders().AcceptLanguage;
        if (acceptLanguage is null)
            return null;

        return acceptLanguage
            .Where(l => (l.Quality ?? 1) > 0)
            .OrderByDescending(l => l.Quality ?? 1)
            .Select(l => ResolveLanguage(l.Value.Value))
            .FirstOrDefault(l => l != null);
    }

    /// <summary>The language to talk to a user in: their own, else the request's, else the default.</summary>
    public string ResolveCulture(ApplicationUser? user, HttpContext? httpContext = null)
        => ResolveLanguage(user?.Language) ?? ResolveRequestLanguage(httpContext) ?? DefaultLanguage;

    /// <summary>
    /// Problems with the translations: the default language is missing, or (when the repo's
    /// Translations folder is present, i.e. in development) the server languages differ from the
    /// client language folders.
    /// </summary>
    public IEnumerable<string> Validate(string? translationsRoot)
    {
        if (!Languages.Contains(DefaultLanguage))
            yield return $"the default language {DefaultLanguage} has no server translations";

        if (translationsRoot is null || !Directory.Exists(translationsRoot))
            yield break;

        var clientLanguages = Directory.GetDirectories(translationsRoot)
            .Select(Path.GetFileName)
            .Where(n => n != null && n != "server" && n.Length == 5 && n[2] == '-')
            .Cast<string>()
            .ToHashSet(StringComparer.Ordinal);

        foreach (var missing in clientLanguages.Except(Languages))
            yield return $"Translations/server/{missing}/ is missing (the client has {missing})";
        foreach (var extra in Languages.Except(clientLanguages))
            yield return $"Translations/server/{extra}/ has no client folder Translations/{extra}/";
    }
}

/// <summary>Logs translation problems at startup (see <see cref="ServerTranslations.Validate"/>).</summary>
[RegisterHostedService]
public class ServerTranslationsCheck(
    ServerTranslations translations,
    IHostEnvironment environment,
    ILogger<ServerTranslationsCheck> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var root = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "..", "Translations"));
        foreach (var problem in translations.Validate(root))
            logger.LogError("Server translations: {Problem}", problem);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

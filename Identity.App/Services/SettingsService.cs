using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Identity.App.Data;
using Identity.App.Services.Settings;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Caching.Memory;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Identity.App.Services;

/// <summary>A section's values and where they come from.</summary>
/// <param name="Effective">The values in use: saved value, else appsettings. Secrets are decrypted.</param>
/// <param name="Defaults">The appsettings values.</param>
/// <param name="OverriddenKeys">The (camelCase JSON) names of the properties saved in the database.</param>
public sealed record SettingsSnapshot<T>(
    T Effective,
    T Defaults,
    IReadOnlySet<string> OverriddenKeys,
    DateTime? UpdatedAt,
    string? UpdatedBy)
{
    /// <summary>True when the property (C# name, e.g. nameof(MailSettings.SmtpHost)) is saved in the database.</summary>
    public bool IsOverridden(string propertyName)
        => OverriddenKeys.Contains(SettingsService.JsonOptions.PropertyNamingPolicy!.ConvertName(propertyName));
}

/// <summary>
/// Settings edited in the admin center (sections implementing <see cref="ISettingsSection{TSelf}"/>),
/// stored in the Settings table on top of appsettings. Singleton: usable from options, hosted
/// services and loggers. Reads are cached; a write clears the cache, raises <see cref="Changed"/>
/// and is audit-logged (the changed property names, never values).
/// </summary>
[RegisterSingleton]
public class SettingsService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    IMemoryCache cache,
    IDataProtectionProvider dataProtectionProvider,
    IHttpContextAccessor httpContextAccessor,
    ILogger<SettingsService> logger)
{
    /// <summary>The JSON format of the stored sections: camelCase, enums as strings.</summary>
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    // Safety net for edits made directly in the database; writes through this service clear it at once.
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(10);

    private static readonly ConcurrentDictionary<Type, SectionShape> Shapes = new();

    private readonly IDataProtector _protector = dataProtectionProvider.CreateProtector("Identity.App.Settings.v1");

    private volatile bool _databaseReady;

    /// <summary>
    /// Called once the migrations have run (Hosting/DataProtectionConfig.MigrateDatabaseAsync).
    /// Until then reads return the appsettings values without touching the database: migrating
    /// builds the EF model, which reads IdentityOptions, which reads the security policies here,
    /// and on a database from before the admin center the Settings table doesn't exist yet.
    /// </summary>
    public void MarkDatabaseReady() => _databaseReady = true;

    /// <summary>Raised with the section key after a section was saved or reset.</summary>
    public event Action<string>? Changed;

    /// <summary>The effective values (cached). Prefer <see cref="GetAsync{T}"/> in async code.</summary>
    public T Get<T>() where T : class, ISettingsSection<T>
        => GetSnapshot<T>().Effective;

    public async Task<T> GetAsync<T>(CancellationToken cancellationToken = default) where T : class, ISettingsSection<T>
        => (await GetSnapshotAsync<T>(cancellationToken)).Effective;

    public SettingsSnapshot<T> GetSnapshot<T>() where T : class, ISettingsSection<T>
    {
        if (!_databaseReady)
            return BuildSnapshot<T>(null);
        if (cache.TryGetValue(CacheKey<T>(), out SettingsSnapshot<T>? cached) && cached != null)
            return cached;

        using var scope = scopeFactory.CreateScope();
        var row = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Settings.Find(T.Key);
        return Cache(BuildSnapshot<T>(row));
    }

    public async Task<SettingsSnapshot<T>> GetSnapshotAsync<T>(CancellationToken cancellationToken = default) where T : class, ISettingsSection<T>
    {
        if (!_databaseReady)
            return BuildSnapshot<T>(null);
        if (cache.TryGetValue(CacheKey<T>(), out SettingsSnapshot<T>? cached) && cached != null)
            return cached;

        using var scope = scopeFactory.CreateScope();
        var row = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Settings
            .FindAsync([T.Key], cancellationToken);
        return Cache(BuildSnapshot<T>(row));
    }

    /// <summary>
    /// Saves a whole section. A value equal to the appsettings value is not stored (it follows
    /// appsettings). Secrets (<see cref="SecretSettingAttribute"/>): null keeps the saved value,
    /// an empty string removes it. Returns the names (camelCase) of the properties whose
    /// effective value changed.
    /// </summary>
    public async Task<IReadOnlyList<string>> SetAsync<T>(T values, CancellationToken cancellationToken = default) where T : class, ISettingsSection<T>
    {
        var shape = ShapeOf<T>();
        var defaults = ToJson(T.FromConfiguration(configuration));
        var incoming = ToJson(values);

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var row = await db.Settings.FindAsync([T.Key], cancellationToken);
        var stored = ParseStored(row);           // secrets still encrypted
        var storedPlain = Decrypt<T>(stored);    // secrets in plain text

        var next = new JsonObject();
        var nextPlain = new JsonObject();
        foreach (var key in shape.Keys)
        {
            var value = incoming[key];
            if (shape.Secrets.Contains(key))
            {
                var text = value?.GetValue<string>();
                if (text == null)
                {
                    // Keep what is saved.
                    if (stored.TryGetPropertyValue(key, out var kept) && storedPlain.ContainsKey(key))
                    {
                        next[key] = kept?.DeepClone();
                        nextPlain[key] = storedPlain[key]?.DeepClone();
                    }
                }
                else if (text.Length > 0)
                {
                    next[key] = _protector.Protect(text);
                    nextPlain[key] = text;
                }
                continue;
            }

            if (JsonNode.DeepEquals(value, defaults[key]))
                continue;
            next[key] = value?.DeepClone();
            nextPlain[key] = value?.DeepClone();
        }

        var before = Merge(defaults, storedPlain, shape);
        var after = Merge(defaults, nextPlain, shape);
        var changed = shape.Keys.Where(k => !JsonNode.DeepEquals(before[k], after[k])).ToList();
        var storageChanged = !JsonNode.DeepEquals(stored, next);
        if (!storageChanged)
            return changed;

        if (next.Count == 0)
        {
            if (row != null)
                db.Settings.Remove(row);
        }
        else
        {
            if (row == null)
            {
                row = new Setting { Key = T.Key };
                db.Settings.Add(row);
            }
            row.Value = next.ToJsonString(JsonOptions);
            row.IsSecret = shape.Secrets.Any(next.ContainsKey);
            row.UpdatedAt = DateTime.UtcNow;
            row.UpdatedBy = CurrentActor();
        }
        await db.SaveChangesAsync(cancellationToken);

        OnSaved<T>(scope, changed);
        return changed;
    }

    /// <summary>Removes the saved values of a section: everything follows appsettings again.</summary>
    public async Task ResetAsync<T>(CancellationToken cancellationToken = default) where T : class, ISettingsSection<T>
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var row = await db.Settings.FindAsync([T.Key], cancellationToken);
        if (row == null)
            return;

        var changed = ParseStored(row).Select(p => p.Key).Where(ShapeOf<T>().Keys.Contains).ToList();
        db.Settings.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
        OnSaved<T>(scope, changed);
    }

    private void OnSaved<T>(IServiceScope scope, IReadOnlyList<string> changed) where T : class, ISettingsSection<T>
    {
        cache.Remove(CacheKey<T>());
        if (changed.Count > 0)
        {
            scope.ServiceProvider.GetRequiredService<SecurityAudit>()
                .Log(SecurityEvent.SettingsUpdated, detail: $"section={T.Key} changed={string.Join(',', changed)}");
        }

        try
        {
            Changed?.Invoke(T.Key);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "A settings change handler failed for section {Section}.", T.Key);
        }
    }

    private SettingsSnapshot<T> BuildSnapshot<T>(Setting? row) where T : class, ISettingsSection<T>
    {
        var shape = ShapeOf<T>();
        var defaults = T.FromConfiguration(configuration);
        var overrides = Decrypt<T>(ParseStored(row));
        var effective = Merge(ToJson(defaults), overrides, shape).Deserialize<T>(JsonOptions)!;
        var overriddenKeys = overrides.Select(p => p.Key).Where(shape.Keys.Contains).ToFrozenSet();
        return new SettingsSnapshot<T>(effective, defaults, overriddenKeys, row?.UpdatedAt, row?.UpdatedBy);
    }

    private SettingsSnapshot<T> Cache<T>(SettingsSnapshot<T> snapshot) where T : class, ISettingsSection<T>
        => cache.Set(CacheKey<T>(), snapshot, CacheLifetime);

    private static string CacheKey<T>() where T : class, ISettingsSection<T> => $"settings:{T.Key}";

    /// <summary>The appsettings values with the saved ones on top (only known properties).</summary>
    private static JsonObject Merge(JsonObject defaults, JsonObject overrides, SectionShape shape)
    {
        var merged = (JsonObject)defaults.DeepClone();
        foreach (var (key, value) in overrides)
        {
            if (shape.Keys.Contains(key))
                merged[key] = value?.DeepClone();
        }
        return merged;
    }

    private JsonObject ParseStored(Setting? row)
    {
        if (row == null || string.IsNullOrWhiteSpace(row.Value))
            return [];
        try
        {
            return JsonNode.Parse(row.Value) as JsonObject ?? [];
        }
        catch (JsonException exception)
        {
            logger.LogError(exception, "The saved settings of section {Section} are not valid JSON; appsettings are used.", row.Key);
            return [];
        }
    }

    /// <summary>A copy with the secrets decrypted; a secret that cannot be decrypted is left out.</summary>
    private JsonObject Decrypt<T>(JsonObject stored) where T : class, ISettingsSection<T>
    {
        var shape = ShapeOf<T>();
        var result = new JsonObject();
        foreach (var (key, value) in stored)
        {
            if (!shape.Secrets.Contains(key) || value == null)
            {
                result[key] = value?.DeepClone();
                continue;
            }

            try
            {
                result[key] = _protector.Unprotect(value.GetValue<string>());
            }
            catch (Exception exception) when (exception is CryptographicException or InvalidOperationException or FormatException)
            {
                // Typically: the Data Protection keys were lost (DataProtectionKeys table emptied).
                logger.LogError(exception, "Cannot decrypt the saved secret {Section}.{Key}; the appsettings value is used. Save it again.",
                    T.Key, key);
            }
        }
        return result;
    }

    private static JsonObject ToJson<T>(T value)
        => JsonSerializer.SerializeToNode(value, JsonOptions) as JsonObject ?? [];

    private string? CurrentActor()
    {
        var principal = httpContextAccessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true)
            return null;
        return principal.GetClaim(Claims.Subject) ?? principal.GetClaim(Claims.ClientId);
    }

    private static SectionShape ShapeOf<T>() => Shapes.GetOrAdd(typeof(T), static type =>
    {
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p is { CanRead: true, CanWrite: true } && p.GetCustomAttribute<JsonIgnoreAttribute>() == null)
            .ToList();

        string JsonName(PropertyInfo p)
            => p.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? JsonOptions.PropertyNamingPolicy!.ConvertName(p.Name);

        foreach (var secret in properties.Where(p => p.GetCustomAttribute<SecretSettingAttribute>() != null))
        {
            if (secret.PropertyType != typeof(string))
                throw new InvalidOperationException($"{type.Name}.{secret.Name}: [SecretSetting] only applies to string properties.");
        }

        return new SectionShape(
            properties.Select(JsonName).ToFrozenSet(),
            properties.Where(p => p.GetCustomAttribute<SecretSettingAttribute>() != null).Select(JsonName).ToFrozenSet());
    });

    private sealed record SectionShape(FrozenSet<string> Keys, FrozenSet<string> Secrets);
}

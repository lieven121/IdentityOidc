namespace Identity.App.Services.Settings;

/// <summary>
/// A settings section that admins can edit in the admin center, read and written through
/// <see cref="SettingsService"/>. The effective value of each property is the value saved in the
/// database if there is one, else the appsettings value (<see cref="FromConfiguration"/>).
/// </summary>
/// <remarks>
/// Keep sections flat: the stored overrides are merged per top-level property. The class is
/// serialized with <see cref="SettingsService.JsonOptions"/> (camelCase, enums as strings), so
/// renaming a property drops its saved value. Mark secrets with <see cref="SecretSettingAttribute"/>.
/// </remarks>
public interface ISettingsSection<TSelf> where TSelf : class, ISettingsSection<TSelf>
{
    /// <summary>The key in the Settings table, e.g. "Mail".</summary>
    static abstract string Key { get; }

    /// <summary>The values from appsettings: the defaults the saved values override.</summary>
    static abstract TSelf FromConfiguration(IConfiguration configuration);
}

/// <summary>
/// A string property that is stored encrypted (IDataProtector) and must never be returned by an
/// API or logged. In <see cref="SettingsService.SetAsync{T}"/>, null keeps the saved value and
/// an empty string removes it (back to appsettings).
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SecretSettingAttribute : Attribute;

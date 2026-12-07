using Identity.App.Data;
using Identity.App.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Identity.App.Hosting;

public static class DataProtectionConfig
{
    /// <summary>
    /// Keeps the Data Protection key ring in the database (DataProtectionKeys table). Without it
    /// the keys live in the user profile or the container's file system: a new container would
    /// sign everyone out and could no longer decrypt the secrets saved in the admin center
    /// (Services/SettingsService).
    /// </summary>
    public static IHostApplicationBuilder ConfigureDataProtection(this IHostApplicationBuilder app)
    {
        app.Services.AddDataProtection()
            .SetApplicationName("Identity.App")
            .PersistKeysToDbContext<ApplicationDbContext>();

        app.Services.AddMemoryCache();
        return app;
    }

    /// <summary>
    /// Applies the EF Core migrations. Runs before the host starts, so the hosted services (the
    /// Data Protection key ring loader, OpenIddictWorker, ...) find the tables.
    /// </summary>
    public static async Task MigrateDatabaseAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
        app.Services.GetRequiredService<SettingsService>().MarkDatabaseReady();
    }
}

using Identity.App.Data;
using Identity.App.EndPoints;
using Identity.App.EndPoints.Admin;
using Identity.App.EndPoints.External;
using Identity.App.EndPoints.Identity;
using Identity.App.EndPoints.OpenIdConnect;
using Identity.App.EndPoints.Users;
using Identity.App.Hosting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// OpenTelemetry, health checks, service discovery and resilience (Identity.ServiceDefaults).
// Telemetry is only exported when OTEL_EXPORTER_OTLP_ENDPOINT is set, e.g. by the Aspire app host.
builder.AddServiceDefaults();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    //options.UseSqlServer(connectionString);
    options.UseSqlite(connectionString);
});

builder.Services
    .AutoRegisterFromIdentityApp()
    .AddHttpContextAccessor();

builder
    .ConfigureDataProtection()
    .ConfigureInMemoryLogging()
    .ConfigureIdentity()
    .ConfigureOpenIddict()
    .ConfigureCors()
    .ConfigureSwagger()
    .ConfigureRateLimiting()
    .ConfigureReverseProxySupport();


builder.Services
    .AddAntiforgery();

builder.Services
    .AddDatabaseDeveloperPageExceptionFilter();


builder.ConfigureEmail();

var app = builder.Build();
app.UseSecurityHeaders();
app.UseSwagger();
app.UseUrlsFromConfig();


app.UseReverseProxySupport();
app.UseOpenIddict();
app.UseRateLimiter();
app.UseAntiforgery();
app.UseAuthentication();
app.UseAuthorization();

var apiEnpoints = app
    .MapGroup("api")
    .RequireCors(CorsConfig.ApiPolicy);


apiEnpoints.MapStatusEndpoints();
apiEnpoints.MapBrandingEndpoints();
apiEnpoints.MapUsersEndpoints();
apiEnpoints.MapAdminEndpoints();
apiEnpoints.MapExternalEndpoints();

apiEnpoints.MapIdentityEndpoints();

app.MapOpenIdConnectEndpoints();

// /health and /alive (Development only); mapped before the SPA fallback so it doesn't swallow them.
app.MapDefaultEndpoints();

app.UseVueFallbackSpa();


await app.MigrateDatabaseAsync();

await app.StartAsync();

await app.GenerateClients();

await app.WaitForShutdownAsync();

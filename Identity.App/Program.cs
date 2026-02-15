using Identity.App.Data;
using Identity.App.EndPoints;
using Identity.App.EndPoints.External;
using Identity.App.EndPoints.Identity;
using Identity.App.EndPoints.OpenIdConnect;
using Identity.App.EndPoints.Users;
using Identity.App.Hosting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    //options.UseSqlServer(connectionString);
    options.UseSqlite(connectionString);
});

builder.Services
    .AutoRegisterFromIdentityApp();

builder
    .ConfigureIdentity()
    .ConfigureOpenIddict()
    .ConfigureCors()
    .ConfigureSwagger()
    .ConfigureReverseProxySupport();

builder.Services.AddPasskeySupport(builder.Configuration);

builder.Services
    .AddDistributedMemoryCache();

builder.Services
    .AddAntiforgery();

builder.Services
    .AddSession(options =>
    {
        options.IdleTimeout = TimeSpan.FromMinutes(10);
        options.Cookie.HttpOnly = true;
        options.Cookie.IsEssential = true;
    });

builder.Services
    .AddDatabaseDeveloperPageExceptionFilter();



//builder.Services.AddSingleton<IEmailSender<ApplicationUser>, IdentityNoOpEmailSender>();

var app = builder.Build();
app.UseSwagger();
app.UseUrlsFromConfig();


app.UseReverseProxySupport();
app.UseSession();
app.UseOpenIddict();
app.UseAntiforgery();
app.UseAuthentication();
app.UseAuthorization();

var apiEnpoints = app
    .MapGroup("api");


apiEnpoints.MapStatusEndpoints();
apiEnpoints.MapUsersEndpoints();
apiEnpoints.MapExternalEndpoints();

apiEnpoints.MapIdentityEndpoints();

app.MapOpenIdConnectEndpoints();

app.UseVueFallbackSpa();


await app.StartAsync();

await app.GenerateClients();

await app.WaitForShutdownAsync();
